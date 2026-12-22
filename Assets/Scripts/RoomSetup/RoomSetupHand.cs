using System.Collections.Generic;
using UnityEngine;

namespace BugFreeProductions.Tools
{
    /// <summary>
    /// The furniture in the teacher's hand: one item, or a table together with its chairs.
    /// It floats ahead of the teacher, stands on the floor or hangs on the wall, and clicks into place
    /// next to other furniture. Green fits, red does not.
    /// </summary>
    public class RoomSetupHand
    {
        private const float TURN_STEP = 15f;
        private const float ALLOWED_OVERLAP = 0.02f;
        private const float FIRST_DISTANCE = 5f;
        private const float FARTHEST = 12f;

        // Just past the inventory, so looking down does not bring the item up to the teacher's face
        private const float NEAREST = 0.9f;

        // From well under the table to clear of it. Armrests are too high to go under one.
        private static readonly float[] SEAT_GAPS = { 0.12f, 0.25f, 0.4f, 0.55f };

        private class Carried
        {
            public RoomSetupItem item;
            public Vector3 offset;
            public float yaw;
            public Vector3 oldPosition;
            public Quaternion oldRotation;
        }

        private readonly RoomShape room;
        private readonly List<RoomSetupItem> placedItems;
        private readonly List<Carried> carried = new List<Carried>();
        private readonly Collider[] nearby = new Collider[128];

        private Bounds bounds;
        private float yaw;
        private float distance = FIRST_DISTANCE;
        private bool wasSnapped;

        // New items keep the direction of the last one, so a row of desks lines up.
        private float newItemYaw;

        public RoomSetupHand(RoomShape aRoom, List<RoomSetupItem> aPlacedItems)
        {
            room = aRoom;
            placedItems = aPlacedItems;
        }

        public bool IsEmpty { get { return carried.Count == 0; } }
        /// <summary>True for an item that came from the inventory, false for one that already stood in the room</summary>
        public bool IsNew { get; private set; }
        public bool CanPlace { get; private set; }
        /// <summary>True in the frame that the item clicked into place</summary>
        public bool HasJustSnapped { get; private set; }
        public Vector3 Center { get { return Main.item.transform.TransformPoint(Main.item.Bounds.center); } }

        public Vector3 Size { get { return Main.item.Bounds.size; } }

        private Carried Main { get { return carried[0]; } }
        private bool IsOnWall { get { return Main.item.TryGetComponent(out WallPlacableFactoryItemBody _); } }

        #region Taking and putting down
        public void Take(RoomSetupItem item)
        {
            Carry(item, item);
            IsNew = true;
            StartHolding(newItemYaw);
        }

        /// <param name="chairs">Chairs that come along with a table. Can be empty</param>
        public void PickUp(RoomSetupItem item, List<RoomSetupItem> chairs, Vector3 teacher)
        {
            Carry(item, item);
            foreach (RoomSetupItem chair in chairs)
            {
                Carry(chair, item);
            }
            foreach (Carried one in carried)
            {
                placedItems.Remove(one.item);
            }

            IsNew = false;
            Vector3 away = item.transform.position - teacher;
            away.y = 0;
            distance = Mathf.Clamp(away.magnitude, NEAREST, FARTHEST);
            StartHolding(item.transform.eulerAngles.y);
        }

        public void Place()
        {
            newItemYaw = Main.item.transform.eulerAngles.y;
            SetDown();
        }

        /// <summary>A new item goes back to the inventory. An item from the room returns to where it stood.</summary>
        public void Cancel()
        {
            if (IsNew)
            {
                Store();
                return;
            }
            foreach (Carried one in carried)
            {
                one.item.transform.SetPositionAndRotation(one.oldPosition, one.oldRotation);
            }
            SetDown();
        }

        public void Store()
        {
            foreach (Carried one in carried)
            {
                one.item.Item.RemoveItem();
            }
            carried.Clear();
        }

        private void Carry(RoomSetupItem item, RoomSetupItem main)
        {
            Transform mainItem = main.transform;
            carried.Add(new Carried
            {
                item = item,
                offset = Quaternion.Inverse(mainItem.rotation) * (item.transform.position - mainItem.position),
                yaw = item.transform.eulerAngles.y - mainItem.eulerAngles.y,
                oldPosition = item.transform.position,
                oldRotation = item.transform.rotation
            });
        }

        private void StartHolding(float aYaw)
        {
            yaw = aYaw;
            wasSnapped = false;
            CanPlace = false;

            bounds = Main.item.Bounds;
            foreach (Carried one in carried)
            {
                Bounds own = one.item.Bounds;
                for (int i = 0; i < 8; i++)
                {
                    Vector3 corner = own.center + Vector3.Scale(own.extents,
                        new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                    bounds.Encapsulate(one.offset + Quaternion.Euler(0, one.yaw, 0) * corner);
                }
                one.item.Show(RoomSetupItem.Look.Blocked);
            }
        }

        private void SetDown()
        {
            foreach (Carried one in carried)
            {
                one.item.Show(RoomSetupItem.Look.Normal);
                placedItems.Add(one.item);
            }
            carried.Clear();

            // The next item is checked against these right away.
            Physics.SyncTransforms();
        }
        #endregion

        #region Aiming
        public void Aim(Ray pointer, Vector3 teacher, int turn, float farther)
        {
            yaw += turn * TURN_STEP;
            distance = Mathf.Clamp(distance + farther, NEAREST, FARTHEST);

            bool isSnapped = false;
            bool fits = IsOnWall ? AimAtWall(pointer) : AimAtFloor(pointer, teacher, out isSnapped);
            CanPlace = fits && !IsTouchingOther();
            HasJustSnapped = isSnapped && !wasSnapped;
            wasSnapped = isSnapped;

            foreach (Carried one in carried)
            {
                one.item.Show(CanPlace ? RoomSetupItem.Look.Fits : RoomSetupItem.Look.Blocked);
            }
        }

        private bool AimAtWall(Ray pointer)
        {
            if (!room.TryWallPoint(pointer, out RoomShape.WallPoint wallPoint))
            {
                return false;
            }
            float hangHeight = Main.item.GetComponent<WallPlacableFactoryItemBody>().HangHeight;
            bool fits = room.TryHangOnWall(wallPoint, bounds, hangHeight, out Vector3 position, out float wallYaw);
            MoveTo(position, wallYaw);
            return fits;
        }

        private bool AimAtFloor(Ray pointer, Vector3 teacher, out bool isSnapped)
        {
            isSnapped = false;
            if (!room.TryFloorPoint(pointer, out Vector3 aim))
            {
                return false;
            }
            aim = RoomShape.KeepNear(aim, teacher, distance);

            isSnapped = TrySnap(aim);
            if (isSnapped)
            {
                return true;
            }

            aim = RoomShape.KeepAway(aim, yaw, bounds, teacher, NEAREST);
            Vector3 position = room.KeepInside(aim, yaw, bounds);
            MoveTo(position, yaw);
            return room.Contains(position);
        }

        // Leaves the item in the nearest free spot next to other furniture, if there is one within reach.
        private bool TrySnap(Vector3 aim)
        {
            string category = Main.item.Category;
            bool isTable = category == RoomSetupInventory.TABLES;
            if (!isTable && category != RoomSetupInventory.CHAIRS)
            {
                return false;
            }

            RoomSnap.Spot best = new RoomSnap.Spot { distance = float.MaxValue };
            foreach (RoomSetupItem table in placedItems)
            {
                if (table.Category != RoomSetupInventory.TABLES)
                {
                    continue;
                }

                Vector3 position = table.transform.position;
                float tableYaw = table.transform.eulerAngles.y;
                if (isTable)
                {
                    if (RoomSnap.TryBesideTable(aim, yaw, Main.item.Bounds, position, tableYaw, table.Bounds, out RoomSnap.Spot side))
                    {
                        KeepIfFree(ref best, side);
                    }
                    continue;
                }

                foreach (float gap in SEAT_GAPS)
                {
                    if (RoomSnap.TrySeat(aim, position, tableYaw, table.Bounds, gap, out RoomSnap.Spot seat) && KeepIfFree(ref best, seat))
                    {
                        break;
                    }
                }
            }

            if (best.distance == float.MaxValue)
            {
                return false;
            }
            MoveTo(best.position, best.yaw);
            return true;
        }

        private bool KeepIfFree(ref RoomSnap.Spot best, RoomSnap.Spot spot)
        {
            if (spot.distance >= best.distance)
            {
                return false;
            }
            Vector3 inside = room.KeepInside(spot.position, spot.yaw, bounds);
            if (Vector3.Distance(inside, spot.position) > ALLOWED_OVERLAP || !room.Contains(spot.position))
            {
                return false;
            }
            MoveTo(spot.position, spot.yaw);
            if (IsTouchingOther())
            {
                return false;
            }
            best = spot;
            return true;
        }

        private void MoveTo(Vector3 position, float aYaw)
        {
            Quaternion rotation = Quaternion.Euler(0, aYaw, 0);
            foreach (Carried one in carried)
            {
                one.item.transform.SetPositionAndRotation(position + rotation * one.offset, Quaternion.Euler(0, aYaw + one.yaw, 0));
            }
        }

        // Compares the real collider shapes, so a chair can be pushed under a desk.
        private bool IsTouchingOther()
        {
            foreach (Carried one in carried)
            {
                Transform held = one.item.transform;
                int count = Physics.OverlapBoxNonAlloc(held.TransformPoint(one.item.Bounds.center), one.item.Bounds.extents, nearby,
                    held.rotation, ~0, QueryTriggerInteraction.Collide);

                for (int i = 0; i < count; i++)
                {
                    RoomSetupItem other = nearby[i].GetComponentInParent<RoomSetupItem>();
                    if (other != null && placedItems.Contains(other) && IsTouching(one.item, nearby[i]))
                    {
                        return true;
                    }
                }
            }
            return false;
        }

        private static bool IsTouching(RoomSetupItem item, Collider other)
        {
            foreach (Collider part in item.Colliders)
            {
                if (Physics.ComputePenetration(
                        part, part.transform.position, part.transform.rotation,
                        other, other.transform.position, other.transform.rotation,
                        out _, out float depth) && depth > ALLOWED_OVERLAP)
                {
                    return true;
                }
            }
            return false;
        }
        #endregion
    }
}
