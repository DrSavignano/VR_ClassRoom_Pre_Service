using UnityEngine;

namespace BugFreeProductions.Tools
{
    /// <summary>
    /// Where a held item clicks into place next to furniture that already stands in the room:
    /// desks edge to edge, and chairs at the seats around a table.
    /// Bounds are in the item's own space, around its pivot.
    /// </summary>
    public static class RoomSnap
    {
        public struct Spot
        {
            public Vector3 position;
            public float yaw;
            /// <summary>How far the item was aimed from here</summary>
            public float distance;
        }

        private const float TABLE_REACH = 0.4f;
        private const float SEAT_REACH = 0.5f;
        private const float SEAT_WIDTH = 0.9f;
        private const float ROUND_TABLE_STEP = 45f;

        /// <summary>
        /// Lines a table up against the nearest side of another one.
        /// </summary>
        public static bool TryBesideTable(Vector3 aim, float yaw, Bounds held, Vector3 tablePosition, float tableYaw, Bounds table, out Spot spot)
        {
            spot = new Spot { distance = float.MaxValue };
            if (IsRound(held) || IsRound(table))
            {
                return false;
            }

            // The held table keeps the quarter turn that is closest to how the teacher turned it.
            int quarters = Mathf.RoundToInt(Mathf.DeltaAngle(tableYaw, yaw) / 90);
            bool isSideways = quarters % 2 != 0;
            float heldX = isSideways ? held.extents.z : held.extents.x;
            float heldZ = isSideways ? held.extents.x : held.extents.z;

            spot.yaw = tableYaw + quarters * 90;
            Vector3 toHeldCenter = Flat(held.center, spot.yaw);
            Vector3 tableCenter = tablePosition + Flat(table.center, tableYaw);
            Vector3 right = RoomShape.Direction(tableYaw + 90);
            Vector3 forward = RoomShape.Direction(tableYaw);

            // On every side: centered, or level with either end.
            for (int side = -1; side <= 1; side += 2)
            {
                for (int slide = -1; slide <= 1; slide++)
                {
                    Vector3 end = right * side * (table.extents.x + heldX) + forward * slide * (table.extents.z - heldZ);
                    Keep(ref spot, aim, tableCenter + end - toHeldCenter);

                    Vector3 front = forward * side * (table.extents.z + heldZ) + right * slide * (table.extents.x - heldX);
                    Keep(ref spot, aim, tableCenter + front - toHeldCenter);
                }
            }
            return spot.distance <= TABLE_REACH;
        }

        /// <summary>
        /// Finds the nearest seat at a table, facing it.
        /// </summary>
        /// <param name="gap">From the edge of the table to the chair's pivot</param>
        public static bool TrySeat(Vector3 aim, Vector3 tablePosition, float tableYaw, Bounds table, float gap, out Spot spot)
        {
            spot = new Spot { distance = float.MaxValue };
            Vector3 center = tablePosition + Flat(table.center, tableYaw);

            if (IsRound(table))
            {
                float step = Mathf.RoundToInt((RoomShape.Yaw(aim - center) - tableYaw) / ROUND_TABLE_STEP);
                float outward = tableYaw + step * ROUND_TABLE_STEP;
                float radius = Mathf.Max(table.extents.x, table.extents.z);
                spot.yaw = outward + 180;
                Keep(ref spot, aim, center + RoomShape.Direction(outward) * (radius + gap));
                return spot.distance <= SEAT_REACH;
            }

            for (int side = 0; side < 4; side++)
            {
                float outward = tableYaw + side * 90;
                bool isLongSide = side % 2 == 0;
                float depth = isLongSide ? table.extents.z : table.extents.x;
                float width = 2 * (isLongSide ? table.extents.x : table.extents.z);
                int seats = Mathf.Max(1, Mathf.FloorToInt(width / SEAT_WIDTH));

                for (int i = 0; i < seats; i++)
                {
                    float along = ((i + 0.5f) / seats - 0.5f) * width;
                    float before = spot.distance;
                    Keep(ref spot, aim, center + RoomShape.Direction(outward) * (depth + gap) + RoomShape.Direction(outward + 90) * along);
                    if (spot.distance < before)
                    {
                        spot.yaw = outward + 180;
                    }
                }
            }
            return spot.distance <= SEAT_REACH;
        }

        /// <summary>How far a point on the floor is from the edge of a table. Zero under it.</summary>
        public static float DistanceToTable(Vector3 point, Vector3 tablePosition, float tableYaw, Bounds table)
        {
            Vector3 offset = point - (tablePosition + Flat(table.center, tableYaw));
            float x = Mathf.Max(0, Mathf.Abs(Vector3.Dot(offset, RoomShape.Direction(tableYaw + 90))) - table.extents.x);
            float z = Mathf.Max(0, Mathf.Abs(Vector3.Dot(offset, RoomShape.Direction(tableYaw))) - table.extents.z);
            return new Vector3(x, 0, z).magnitude;
        }

        /// <summary>A flat offset in an item's own space, as a direction in the room.</summary>
        public static Vector3 Flat(Vector3 offset, float yaw)
        {
            return RoomShape.Direction(yaw + 90) * offset.x + RoomShape.Direction(yaw) * offset.z;
        }

        // As wide as it is deep. The catalog's only such table is round.
        private static bool IsRound(Bounds table)
        {
            return Mathf.Abs(table.extents.x - table.extents.z) < 0.1f * table.extents.x;
        }

        private static void Keep(ref Spot best, Vector3 aim, Vector3 candidate)
        {
            candidate.y = 0;
            Vector3 miss = candidate - aim;
            miss.y = 0;
            if (miss.magnitude < best.distance)
            {
                best.position = candidate;
                best.distance = miss.magnitude;
            }
        }
    }
}
