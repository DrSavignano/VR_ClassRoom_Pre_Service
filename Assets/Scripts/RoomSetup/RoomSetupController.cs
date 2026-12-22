using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace BugFreeProductions.Tools
{
    /// <summary>
    /// The teacher's room setup mode. Opens a blank room, or a saved one, and lets the teacher furnish it
    /// from an inventory: pick an item, aim, place it, and pick it up again later to move it.
    /// Every change is saved right away in the same file as other rooms (see JSONPlacementMannager).
    /// </summary>
    public class RoomSetupController : MonoBehaviour
    {
        public const string SCENE_NAME = "RoomSetup";

        private const string DEFAULT_ROOM_NAME = "MyClassroom";
        private const float TURN_STEP = 15f;
        private const float REACH = 30f;
        private const float ALLOWED_OVERLAP = 0.02f;

        // Just past the inventory bar, so looking down does not bring the item in hand up to the teacher's face
        private const float HOLD_DISTANCE = 0.9f;

        [SerializeField] private Vector3 blankRoomSize = new Vector3(9, 3.2f, 7);
        [SerializeField] private Material floorMaterial;
        [SerializeField] private Material wallMaterial;
        [SerializeField] private Material ceilingMaterial;

        private RoomShape room;
        private RoomSetupInput input;
        private RoomSetupRig rig;
        private RoomSetupInventory inventory;
        private RoomSetupMenu menu;
        private bool isInventoryOpen = true;

        private readonly List<PlacableFactoryItem> placedItems = new List<PlacableFactoryItem>();
        private readonly Collider[] nearby = new Collider[128];

        // The item pointed at while the hand is empty
        private PlacableFactoryItem pointedItem;

        // The item in hand
        private PlacableFactoryItem heldItem;
        private Collider[] heldColliders;
        private Bounds heldBounds;
        private bool isHeldItemNew;
        private bool canPlace;
        private float heldYaw;
        private Vector3 pickedUpPosition;
        private Quaternion pickedUpRotation;

        // New items keep the direction of the last one, so a row of desks lines up.
        private float newItemYaw;

        private void Start()
        {
            RemoveClassroomInput();
            LoadRoom();
            BuildRoom();

            input = new RoomSetupInput();
            inventory = new RoomSetupInventory();

            rig = new GameObject("Teacher").AddComponent<RoomSetupRig>();
            rig.transform.position = room.Middle;
            rig.Build(input.IsVR);

            menu = new GameObject("Room Setup Menu").AddComponent<RoomSetupMenu>();
            menu.Build(rig.Head, input.IsVR, inventory);

            SaveRoom();
            TakeSelectedItem();
            RefreshInventory();
        }

        private void Update()
        {
            input.Read();

            if (input.Leave)
            {
                LeaveRoom();
                return;
            }

            rig.Move(input, room, !input.IsVR || !isInventoryOpen, heldItem == null);

            if (input.ToggleInventory && (heldItem == null || isHeldItemNew))
            {
                ToggleInventory();
            }
            if (isInventoryOpen && input.Browse != Vector2Int.zero)
            {
                PutHeldItemBack();
                inventory.Browse(input.Browse);
                TakeSelectedItem();
                RefreshInventory();
            }

            if (heldItem != null)
            {
                UpdateHeldItem();
            }
            else
            {
                UpdatePointedItem();
            }

            menu.ShowHints(Hints());
        }

        #region Room
        // The classroom scene keeps its input manager, with its own menus and buttons, when scenes change.
        // It makes a new one when it opens again.
        private void RemoveClassroomInput()
        {
            foreach (BaseInputManager manager in FindObjectsOfType<BaseInputManager>(true))
            {
                Destroy(manager.gameObject);
            }
        }

        private void LoadRoom()
        {
            JSONPlacementMannager saves = JSONPlacementMannager.Instance;

            // Coming from the start menu, the room's items are already in the scene.
            // Opened directly, no room has been chosen yet.
            if (saves.RoomConfigPath == saves.NotRoom)
            {
                saves.RoomConfigPath = DEFAULT_ROOM_NAME;
                saves.ReadRoomConfig();
            }

            List<Vector3> corners = new List<Vector3>();
            foreach (ObjectPlacement placement in ObjectPlacementReadWrite.Instance.ReadObjectPlacements(SavePath()))
            {
                if (placement.id == saves.RoomID)
                {
                    corners.Add(new Vector3(placement.tpX, 0, placement.tpZ));
                }
            }
            room = corners.Count >= 3
                ? new RoomShape(corners, blankRoomSize.y)
                : RoomShape.Rectangle(blankRoomSize.x, blankRoomSize.z, blankRoomSize.y);

            foreach (PlacableFactoryItem item in FindObjectsOfType<PlacableFactoryItem>())
            {
                if (item.ID == saves.RoomID)
                {
                    // Corner markers are only for drawing a room by hand.
                    item.gameObject.SetActive(false);
                }
                else
                {
                    HoldStill(item);
                    placedItems.Add(item);
                }
            }
        }

        private void BuildRoom()
        {
            List<Vector3> ceilingCorners = new List<Vector3>();
            foreach (Vector3 corner in room.Corners)
            {
                ceilingCorners.Add(corner + Vector3.up * room.Height);
            }

            MeshGenerator.GenerateFlatMesh(room.Corners, floorMaterial, "Setup Floor");
            MeshGenerator.GenerateFlatMesh(ceilingCorners, ceilingMaterial, RoomGenerator.CEILING_MESH_NAME);
            MeshGenerator.GenerateWallMeshes(room.Corners, wallMaterial, room.Height);
        }

        private void LeaveRoom()
        {
            PutHeldItemBack();

            // Otherwise the room's furniture would load into the start menu.
            JSONPlacementMannager saves = JSONPlacementMannager.Instance;
            saves.RoomConfigPath = saves.NotRoom;
            SceneManager.LoadScene(0);
        }

        private void SaveRoom()
        {
            List<ObjectPlacement> placements = new List<ObjectPlacement>();
            foreach (Vector3 corner in room.Corners)
            {
                placements.Add(new ObjectPlacement(corner.x, 0, corner.z, 0, 0, 0, JSONPlacementMannager.Instance.RoomID));
            }
            foreach (PlacableFactoryItem item in placedItems)
            {
                placements.Add(item.ObjectPlacement());
            }

            ObjectPlacementList list = new ObjectPlacementList { objectPlacements = placements.ToArray() };
            ObjectPlacementReadWrite.Instance.WriteObjectPlacements(list, SavePath());
        }

        private static string SavePath()
        {
            JSONPlacementMannager saves = JSONPlacementMannager.Instance;
            return "/" + saves.RoomConfigPath + saves.ObjectPlacementPath;
        }
        #endregion

        #region Hand
        private void ToggleInventory()
        {
            isInventoryOpen = !isInventoryOpen;

            // Closing keeps the item in hand, so the teacher can walk somewhere else to place it.
            if (isInventoryOpen && heldItem == null)
            {
                TakeSelectedItem();
            }
            RefreshInventory();
        }

        private void TakeSelectedItem()
        {
            FactoryItem item = null;
            ObjectPlacement placement = new ObjectPlacement { id = inventory.Selected.Id };
            JSONPlacementMannager.Instance.ABF_SCO.CreateItem(ref item, placement);
            if (item == null)
            {
                Debug.LogError("No factory makes the item " + placement.id);
                return;
            }

            PlacableFactoryItem placable = item.GetComponent<PlacableFactoryItem>();
            placable.FinalizePlacement();
            HoldStill(placable);
            Hold(placable, true, newItemYaw);
        }

        private void PickUp(PlacableFactoryItem item)
        {
            isInventoryOpen = false;
            placedItems.Remove(item);
            pickedUpPosition = item.transform.position;
            pickedUpRotation = item.transform.rotation;
            Hold(item, false, item.transform.eulerAngles.y);
            RefreshInventory();
        }

        private void Hold(PlacableFactoryItem item, bool isNew, float yaw)
        {
            PointAt(null);
            heldItem = item;
            heldColliders = item.GetComponentsInChildren<Collider>();
            heldBounds = MeasureItem(item);
            isHeldItemNew = isNew;
            heldYaw = yaw;
            canPlace = false;
            item.GetComponent<PlacableItemHighlighter>().HighlighNegative();
        }

        private void UpdateHeldItem()
        {
            heldYaw += input.Turn * TURN_STEP;

            bool fits = AimHeldItem();
            SetCanPlace(fits && !IsTouchingOtherItem());

            Vector3 center = heldItem.transform.TransformPoint(heldBounds.center);
            rig.ShowPointer(center, canPlace ? Color.green : Color.red);

            if (input.Select && canPlace)
            {
                PlaceHeldItem();
            }
            else if (input.PutAway)
            {
                isInventoryOpen = false;
                PutHeldItemBack();
                RefreshInventory();
            }
        }

        private bool AimHeldItem()
        {
            Vector3 position;
            bool fits;

            if (heldItem.TryGetComponent(out WallPlacableFactoryItemBody wallBody))
            {
                if (!room.TryWallPoint(rig.Pointer, out RoomShape.WallPoint wallPoint))
                {
                    return false;
                }
                fits = room.TryHangOnWall(wallPoint, heldBounds, wallBody.HangHeight, out position, out float wallYaw);
                heldItem.transform.SetPositionAndRotation(position, Quaternion.Euler(0, wallYaw, 0));
            }
            else
            {
                if (!room.TryFloorPoint(rig.Pointer, out Vector3 floorPoint))
                {
                    return false;
                }
                floorPoint = RoomShape.KeepAway(floorPoint, heldYaw, heldBounds, rig.Head.position, HOLD_DISTANCE);
                position = room.KeepInside(floorPoint, heldYaw, heldBounds);
                fits = room.Contains(position);
                heldItem.transform.SetPositionAndRotation(position, Quaternion.Euler(0, heldYaw, 0));
            }
            return fits;
        }

        // Compares the real collider shapes, so a chair can be pushed under a desk.
        private bool IsTouchingOtherItem()
        {
            Transform held = heldItem.transform;
            int count = Physics.OverlapBoxNonAlloc(held.TransformPoint(heldBounds.center), heldBounds.extents, nearby,
                held.rotation, ~0, QueryTriggerInteraction.Collide);

            for (int i = 0; i < count; i++)
            {
                PlacableFactoryItem other = nearby[i].GetComponentInParent<PlacableFactoryItem>();
                if (other == null || other == heldItem)
                {
                    continue;
                }

                foreach (Collider part in heldColliders)
                {
                    if (Physics.ComputePenetration(
                            part, part.transform.position, part.transform.rotation,
                            nearby[i], nearby[i].transform.position, nearby[i].transform.rotation,
                            out _, out float depth) && depth > ALLOWED_OVERLAP)
                    {
                        return true;
                    }
                }
            }
            return false;
        }

        private void SetCanPlace(bool value)
        {
            if (canPlace != value)
            {
                canPlace = value;
                PlacableItemHighlighter highlighter = heldItem.GetComponent<PlacableItemHighlighter>();
                if (canPlace)
                {
                    highlighter.HighlighPositive();
                }
                else
                {
                    highlighter.HighlighNegative();
                }
            }
        }

        private void PlaceHeldItem()
        {
            bool wasNew = isHeldItemNew;
            if (wasNew)
            {
                newItemYaw = heldYaw;
            }

            SetDown();
            SaveRoom();

            // Like placing from the workshop: with the inventory open, the next copy is ready at once.
            if (wasNew && isInventoryOpen)
            {
                TakeSelectedItem();
            }
            RefreshInventory();
        }

        // A new item goes back to the inventory. An item that was picked up returns to where it stood.
        private void PutHeldItemBack()
        {
            if (heldItem == null)
            {
                return;
            }

            if (isHeldItemNew)
            {
                heldItem.RemoveItem();
                heldItem = null;
            }
            else
            {
                heldItem.transform.SetPositionAndRotation(pickedUpPosition, pickedUpRotation);
                SetDown();
            }
        }

        private void SetDown()
        {
            heldItem.GetComponent<PlacableItemHighlighter>().DeHighlight();
            placedItems.Add(heldItem);
            heldItem = null;
        }

        private void UpdatePointedItem()
        {
            PlacableFactoryItem item = null;
            Ray pointer = rig.Pointer;
            Vector3 end = pointer.GetPoint(REACH);

            if (Physics.Raycast(pointer, out RaycastHit hit, REACH, ~0, QueryTriggerInteraction.Ignore))
            {
                item = hit.collider.GetComponentInParent<PlacableFactoryItem>();
                end = hit.point;
            }
            rig.ShowPointer(end, item != null ? Color.green : Color.white);
            PointAt(item);

            if (item == null)
            {
                return;
            }

            if (input.Select)
            {
                PickUp(item);
            }
            else if (input.PutAway)
            {
                pointedItem = null;
                placedItems.Remove(item);
                item.RemoveItem();
                SaveRoom();
                RefreshInventory();
            }
            else if (item.TryGetComponent(out PresentationScreen screen))
            {
                if (input.NextSlide)
                {
                    screen.NextSlide();
                }
                else if (input.PreviousSlide)
                {
                    screen.PreviousSlide();
                }
            }
        }

        private void PointAt(PlacableFactoryItem item)
        {
            if (item == pointedItem)
            {
                return;
            }
            if (pointedItem != null)
            {
                pointedItem.GetComponent<PlacableItemHighlighter>().DeHighlight();
            }

            // A screen keeps showing its slide while the teacher points at it.
            pointedItem = item;
            if (item != null && !item.TryGetComponent(out PresentationScreen _))
            {
                item.GetComponent<PlacableItemHighlighter>().HighlighPositive();
            }
        }

        // Furniture must not tip over or slide while the teacher arranges the room.
        private static void HoldStill(PlacableFactoryItem item)
        {
            item.GetComponent<Rigidbody>().isKinematic = true;
        }

        private static Bounds MeasureItem(PlacableFactoryItem item)
        {
            Bounds bounds = new Bounds();
            bool isFirst = true;
            Matrix4x4 toItem = item.transform.worldToLocalMatrix;

            foreach (MeshFilter mesh in item.GetComponentsInChildren<MeshFilter>())
            {
                Bounds own = mesh.sharedMesh.bounds;
                Matrix4x4 meshToItem = toItem * mesh.transform.localToWorldMatrix;
                for (int i = 0; i < 8; i++)
                {
                    Vector3 corner = own.center + Vector3.Scale(own.extents,
                        new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                    corner = meshToItem.MultiplyPoint3x4(corner);
                    if (isFirst)
                    {
                        bounds = new Bounds(corner, Vector3.zero);
                        isFirst = false;
                    }
                    bounds.Encapsulate(corner);
                }
            }
            return bounds;
        }
        #endregion

        #region Menu
        private void RefreshInventory()
        {
            menu.ShowInventory(isInventoryOpen, CountInRoom);
        }

        private int CountInRoom(string id)
        {
            int count = 0;
            foreach (PlacableFactoryItem item in placedItems)
            {
                if (item.ID == id)
                {
                    count++;
                }
            }
            return count;
        }

        private string Hints()
        {
            bool isVR = input.IsVR;
            string select = isVR ? "Trigger" : "Click";
            string putAway = isVR ? "B" : "Right click";
            string toggle = isVR ? "Y" : "Tab";

            if (heldItem != null)
            {
                string turn = isVR ? "Right stick" : "Q E";
                string hint = $"{select}: place   {turn}: turn   {putAway}: {(isHeldItemNew ? "put away" : "cancel move")}";
                if (isInventoryOpen)
                {
                    hint += $"   {(isVR ? "Left stick" : "Arrows")}: browse";
                }
                return isHeldItemNew ? $"{hint}   {toggle}: {(isInventoryOpen ? "close" : "inventory")}" : hint;
            }

            if (pointedItem != null)
            {
                string hint = $"{select}: move   {putAway}: put away";
                return pointedItem.TryGetComponent(out PresentationScreen _)
                    ? $"{hint}   {(isVR ? "A" : "N")}: next slide   {(isVR ? "X" : "P")}: previous slide"
                    : hint;
            }

            return $"{toggle}: inventory   {(isVR ? "Left stick" : "W A S D")}: walk   {(isVR ? "Menu" : "M")}: save and leave";
        }
        #endregion
    }
}
