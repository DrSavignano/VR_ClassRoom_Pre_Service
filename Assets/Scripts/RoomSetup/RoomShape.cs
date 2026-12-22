using System.Collections.Generic;
using UnityEngine;

namespace BugFreeProductions.Tools
{
    /// <summary>
    /// The outline of a room: its floor corners and its height.
    /// Answers where a pointer lands on the floor or a wall, and keeps items inside the walls.
    /// Corners are kept clockwise seen from above, the order MeshGenerator needs to face the walls inward.
    /// </summary>
    public class RoomShape
    {
        /// <summary>A spot on a wall, measured from the wall's first corner.</summary>
        public struct WallPoint
        {
            public int wall;
            public float along;
            public float height;
        }

        private readonly List<Vector3> corners;

        public RoomShape(List<Vector3> aCorners, float aHeight)
        {
            corners = new List<Vector3>(aCorners);
            Height = aHeight;

            float signedArea = 0;
            for (int i = 0; i < corners.Count; i++)
            {
                Vector3 a = corners[i];
                Vector3 b = corners[(i + 1) % corners.Count];
                signedArea += a.x * b.z - b.x * a.z;
            }
            if (signedArea > 0)
            {
                corners.Reverse();
            }
        }

        public static RoomShape Rectangle(float width, float depth, float height)
        {
            float x = width / 2;
            float z = depth / 2;
            return new RoomShape(new List<Vector3>
            {
                new Vector3(-x, 0, -z),
                new Vector3(-x, 0, z),
                new Vector3(x, 0, z),
                new Vector3(x, 0, -z)
            }, height);
        }

        public List<Vector3> Corners { get { return corners; } }
        public float Height { get; }

        public Vector3 Middle
        {
            get
            {
                Vector3 sum = Vector3.zero;
                foreach (Vector3 corner in corners)
                {
                    sum += corner;
                }
                return sum / corners.Count;
            }
        }

        public float WallLength(int wall)
        {
            return (corners[(wall + 1) % corners.Count] - corners[wall]).magnitude;
        }

        public Vector3 WallDirection(int wall)
        {
            Vector3 along = corners[(wall + 1) % corners.Count] - corners[wall];
            return along / along.magnitude;
        }

        /// <summary>The direction a wall faces, into the room.</summary>
        public Vector3 WallNormal(int wall)
        {
            Vector3 along = WallDirection(wall);
            return new Vector3(along.z, 0, -along.x);
        }

        public bool Contains(Vector3 point)
        {
            bool inside = false;
            for (int i = 0, j = corners.Count - 1; i < corners.Count; j = i++)
            {
                Vector3 a = corners[i];
                Vector3 b = corners[j];
                if ((a.z > point.z) != (b.z > point.z) &&
                    point.x < (b.x - a.x) * (point.z - a.z) / (b.z - a.z) + a.x)
                {
                    inside = !inside;
                }
            }
            return inside;
        }

        /// <summary>
        /// Where a pointer lands on the floor. Pointing at a wall gives the floor at the foot of that wall.
        /// </summary>
        public bool TryFloorPoint(Ray ray, out Vector3 point)
        {
            if (ray.direction.y < 0)
            {
                point = ray.origin - ray.direction * (ray.origin.y / ray.direction.y);
                if (Contains(point))
                {
                    point.y = 0;
                    return true;
                }
            }

            if (TryWallPoint(ray, out WallPoint wallPoint))
            {
                point = corners[wallPoint.wall] + WallDirection(wallPoint.wall) * wallPoint.along;
                point.y = 0;
                return true;
            }

            point = Vector3.zero;
            return false;
        }

        /// <summary>
        /// The nearest wall in the direction of a pointer. The height is not limited to the wall,
        /// so pointing at the floor still finds the wall behind it.
        /// </summary>
        public bool TryWallPoint(Ray ray, out WallPoint point)
        {
            point = new WallPoint { wall = -1 };
            float nearest = float.MaxValue;

            for (int i = 0; i < corners.Count; i++)
            {
                Vector3 normal = WallNormal(i);
                float approach = Vector3.Dot(normal, ray.direction);
                if (approach > -0.0001f)
                {
                    continue;
                }

                float distance = Vector3.Dot(normal, corners[i] - ray.origin) / approach;
                Vector3 hit = ray.origin + ray.direction * distance;
                float along = Vector3.Dot(hit - corners[i], WallDirection(i));
                if (distance < 0 || distance >= nearest || along < 0 || along > WallLength(i))
                {
                    continue;
                }

                nearest = distance;
                point = new WallPoint { wall = i, along = along, height = hit.y };
            }

            return point.wall >= 0;
        }

        /// <summary>
        /// Moves a floor item so that its footprint stays inside the walls.
        /// </summary>
        /// <param name="bounds">The item's bounds in its own space, around its pivot</param>
        public Vector3 KeepInside(Vector3 position, float yaw, Bounds bounds)
        {
            Vector3 right = Direction(yaw + 90);
            Vector3 forward = Direction(yaw);
            Vector3 toCenter = right * bounds.center.x + forward * bounds.center.z;

            // The second pass settles corners, where moving off one wall can touch the next.
            for (int pass = 0; pass < 2; pass++)
            {
                for (int i = 0; i < corners.Count; i++)
                {
                    Vector3 normal = WallNormal(i);
                    float reach = Mathf.Abs(Vector3.Dot(normal, right)) * bounds.extents.x +
                                  Mathf.Abs(Vector3.Dot(normal, forward)) * bounds.extents.z;
                    float gap = Vector3.Dot(normal, position + toCenter - corners[i]) - reach;
                    if (gap < 0 && IsConvexAt(i))
                    {
                        position -= normal * gap;
                    }
                }
            }
            return position;
        }

        /// <summary>
        /// Moves a floor item straight away from the teacher until its whole footprint is at least this far off.
        /// </summary>
        public static Vector3 KeepAway(Vector3 position, float yaw, Bounds bounds, Vector3 teacher, float distance)
        {
            Vector3 away = Direction(Yaw(position - teacher));
            float right = Vector3.Dot(away, Direction(yaw + 90));
            float forward = Vector3.Dot(away, Direction(yaw));
            float nearest = Vector3.Dot(away, position - teacher) +
                            right * bounds.center.x + forward * bounds.center.z -
                            Mathf.Abs(right) * bounds.extents.x - Mathf.Abs(forward) * bounds.extents.z;
            return position + away * Mathf.Max(0, distance - nearest);
        }

        /// <summary>
        /// Brings a point on the floor back to at most this far from the teacher.
        /// </summary>
        public static Vector3 KeepNear(Vector3 position, Vector3 teacher, float distance)
        {
            Vector3 away = position - teacher;
            away.y = 0;
            return position - away * Mathf.Max(0, 1 - distance / Mathf.Max(away.magnitude, distance));
        }

        /// <summary>
        /// Lines an item up on a wall, slid along and up or down so that it fits.
        /// </summary>
        /// <returns>False if the item is too big for that wall</returns>
        public bool TryHangOnWall(WallPoint point, Bounds bounds, float snapHeight, out Vector3 position, out float yaw)
        {
            Vector3 normal = WallNormal(point.wall);
            Vector3 along = WallDirection(point.wall);
            float length = WallLength(point.wall);
            yaw = Yaw(normal);

            float bottom = point.height - bounds.size.y / 2;
            if (Mathf.Abs(bottom - snapHeight) < 0.25f)
            {
                bottom = snapHeight;
            }
            bottom = Mathf.Clamp(bottom, 0, Mathf.Max(0, Height - bounds.size.y));

            float center = Mathf.Clamp(point.along, Mathf.Min(bounds.extents.x, length / 2),
                Mathf.Max(length - bounds.extents.x, length / 2));

            position = corners[point.wall] + along * center;
            position -= Direction(yaw + 90) * bounds.center.x;
            position.y = bottom - bounds.min.y;

            return bounds.size.x <= length && bounds.size.y <= Height;
        }

        /// <summary>The flat direction of a turn around the vertical axis, in degrees.</summary>
        public static Vector3 Direction(float yaw)
        {
            float radians = yaw * Mathf.Deg2Rad;
            return new Vector3(Mathf.Sin(radians), 0, Mathf.Cos(radians));
        }

        public static float Yaw(Vector3 direction)
        {
            return Mathf.Atan2(direction.x, direction.z) * Mathf.Rad2Deg;
        }

        // Rooms drawn by hand can have an inner corner. The line of a wall next to one cuts through
        // the rest of the room, so it cannot be used to push items inward.
        private bool IsConvexAt(int wall)
        {
            Vector3 normal = WallNormal(wall);
            foreach (Vector3 corner in corners)
            {
                if (Vector3.Dot(normal, corner - corners[wall]) < -0.01f)
                {
                    return false;
                }
            }
            return true;
        }
    }
}
