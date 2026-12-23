using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace BugFreeProductions.Tools
{
    /// <summary>
    /// The teacher's room setup mode, which works like the workshop in Fallout 4. Opens a blank room, or a
    /// saved one. The menu goes from categories down to items. Choosing an item puts a see-through copy
    /// ahead of the teacher, ready to place. With the menu at its categories, furniture in the room can be
    /// picked up again or put away.
    /// Every change is saved right away in the same file as other rooms (see JSONPlacementMannager).
    /// </summary>
    public class RoomSetupController : MonoBehaviour
    {
        public const string SCENE_NAME = "RoomSetup";

        private const string DEFAULT_ROOM_NAME = "MyClassroom";
        private const float REACH = 30f;
        private const float HOLD_FOR_GROUP = 0.4f;
        private const float CHAIR_REACH = 0.7f;

        [SerializeField] private Vector3 blankRoomSize = new Vector3(9, 3.2f, 7);
        [SerializeField] private Material floorMaterial;
        [SerializeField] private Material wallMaterial;
        [SerializeField] private Material ceilingMaterial;

        private readonly List<RoomSetupItem> placedItems = new List<RoomSetupItem>();

        private RoomShape room;
        private RoomSetupInput input;
        private RoomSetupRig rig;
        private RoomSetupInventory inventory;
        private RoomSetupMenu menu;
        private RoomSetupSounds sounds;
        private RoomSetupHand hand;
        private bool isWorkshopOpen = true;

        private RoomSetupItem pointedItem;

        // The chairs at the table pointed at, and since when the select button is held on it
        private List<RoomSetupItem> chairsAtTable = new List<RoomSetupItem>();
        private bool isPressing;
        private float pressTime;

        private void Start()
        {
            inventory = new RoomSetupInventory();

            RemoveClassroomInput();
            LoadRoom();
            BuildRoom();

            input = new RoomSetupInput();
            hand = new RoomSetupHand(room, placedItems);

            rig = new GameObject("Teacher").AddComponent<RoomSetupRig>();
            rig.transform.position = RoomSetupRig.StartPosition(room);
            rig.Build(input.IsVR);

            sounds = new GameObject("Room Setup Sounds").AddComponent<RoomSetupSounds>();
            menu = new GameObject("Room Setup Menu").AddComponent<RoomSetupMenu>();
            menu.Build(rig.Head, input.IsVR, inventory);

            SaveRoom();
            RefreshMenu();
        }

        private void Update()
        {
            input.Read(IsMenuInUse);

            if (input.Leave)
            {
                LeaveRoom();
                return;
            }

            if (input.ChangeRoom && hand.IsEmpty && placedItems.Count == 0)
            {
                ChangeRoom();
                return;
            }

            rig.Move(input, room);

            if (input.ToggleWorkshop)
            {
                SetWorkshopOpen(!isWorkshopOpen);
            }
            else if (input.Back)
            {
                GoBack();
            }
            else if (IsMenuInUse && input.Browse != Vector2Int.zero)
            {
                BrowseMenu(input.Browse);
            }

            if (hand.IsEmpty)
            {
                UpdatePointedItem();
            }
            else
            {
                UpdateHand();
            }

            menu.ShowHints(Hints());
        }

        // While furniture from the room is being moved, the menu makes way.
        private bool IsMenuInUse { get { return isWorkshopOpen && (hand.IsEmpty || hand.IsNew); } }

        #region Room
        // The classroom scene keeps its input manager, with its own menus and buttons, when scenes change.
        // It makes a new one when it opens again.
        private void RemoveClassroomInput()
        {
            foreach (BaseInputManager manager in FindObjectsByType<BaseInputManager>(FindObjectsInactive.Include, FindObjectsSortMode.None))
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

            // A room keeps the walls it was saved with. Its height is saved with each corner in centimeters (as the instance id), rooms from before had none.
            List<Vector3> corners = new List<Vector3>();
            float height = 0;
            if (!RoomTemplates.IsChanging)
            {
                foreach (ObjectPlacement placement in ObjectPlacementReadWrite.Instance.ReadObjectPlacements(SavePath()))
                {
                    if (placement.id == saves.RoomID)
                    {
                        corners.Add(new Vector3(placement.tpX, 0, placement.tpZ));
                        height = Mathf.Max(height, placement.instanceID / 100f);
                    }
                }
            }
            RoomTemplates.IsChanging = false;

            if (corners.Count >= 3)
            {
                room = new RoomShape(corners, height > 0 ? height : blankRoomSize.y);
            }
            else if (RoomTemplates.Selected > 0)
            {
                RoomTemplates.Template template = RoomTemplates.Current;
                room = new RoomShape(new List<Vector3>(template.corners), template.height);
            }
            else
            {
                room = RoomShape.Rectangle(blankRoomSize.x, blankRoomSize.z, blankRoomSize.y);
            }

            foreach (PlacableFactoryItem item in FindObjectsByType<PlacableFactoryItem>(FindObjectsSortMode.None))
            {
                if (item.ID == saves.RoomID)
                {
                    // Corner markers are only for drawing a room by hand.
                    item.gameObject.SetActive(false);
                }
                else
                {
                    placedItems.Add(RoomSetupItem.Prepare(item, inventory.CategoryOf(item.ID)));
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
            CancelHold();

            // Otherwise the room's furniture would load into the start menu.
            JSONPlacementMannager saves = JSONPlacementMannager.Instance;
            saves.RoomConfigPath = saves.NotRoom;
            SceneManager.LoadScene(0);
        }

        // Only while nothing stands in the room yet: starts over in the next blank room.
        private void ChangeRoom()
        {
            RoomTemplates.Next();
            RoomTemplates.IsChanging = true;
            SceneManager.LoadScene(SceneManager.GetActiveScene().name);
        }

        private void SaveRoom()
        {
            List<ObjectPlacement> placements = new List<ObjectPlacement>();
            foreach (Vector3 corner in room.Corners)
            {
                placements.Add(new ObjectPlacement(corner.x, 0, corner.z, 0, 0, 0, JSONPlacementMannager.Instance.RoomID) { instanceID = Mathf.RoundToInt(room.Height * 100) });
            }
            foreach (RoomSetupItem item in placedItems)
            {
                placements.Add(item.Item.ObjectPlacement());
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

        #region Menu
        private void SetWorkshopOpen(bool isOpen)
        {
            CancelHold();
            PointAt(null);
            isWorkshopOpen = isOpen;
            if (isOpen)
            {
                sounds.Open();
            }
            else
            {
                sounds.Close();
            }
            RefreshMenu();
        }

        // One level at a time: cancel a move, leave the category, close the workshop.
        private void GoBack()
        {
            if (!hand.IsEmpty)
            {
                CancelHold();
                sounds.Close();
                RefreshMenu();
            }
            else if (isWorkshopOpen)
            {
                SetWorkshopOpen(false);
            }
        }

        private void BrowseMenu(Vector2Int step)
        {
            if (!inventory.Browse(step))
            {
                return;
            }

            if (!hand.IsEmpty)
            {
                hand.Store();
            }
            if (inventory.IsCategoryOpen)
            {
                TakeSelectedItem();
            }

            if (step.y == 0)
            {
                sounds.Browse();
            }
            else if (inventory.IsCategoryOpen)
            {
                sounds.Open();
            }
            else
            {
                sounds.Close();
            }
            RefreshMenu();
        }

        // An item in hand and an open category go together: letting go of a new item closes its category.
        private void CancelHold()
        {
            if (!hand.IsEmpty)
            {
                hand.Cancel();
            }
            if (inventory.IsCategoryOpen)
            {
                inventory.Browse(Vector2Int.up);
            }
        }

        private void RefreshMenu()
        {
            menu.Show(isWorkshopOpen, IsMenuInUse, JSONPlacementMannager.Instance.RoomConfigPath, CountInRoom,
                hand.IsEmpty ? Vector3.zero : hand.Size);
        }

        private int CountInRoom(string category, string id)
        {
            int count = 0;
            foreach (RoomSetupItem item in placedItems)
            {
                if (item.Category == category && (id == null || item.Item.ID == id))
                {
                    count++;
                }
            }
            return count;
        }

        private string Hints()
        {
            bool isVR = input.IsVR;
            string select = isVR ? "A" : "E";
            string store = isVR ? "X" : "R";
            string back = isVR ? "B" : "TAB";
            string workshop = isVR ? "Y" : "V";

            if (!hand.IsEmpty)
            {
                string place = hand.CanPlace ? Key(select, "PLACE") : RoomSetupMenu.Warning("CAN'T PLACE HERE");
                string turn = Key(isVR ? "TRIGGERS" : "LEFT / RIGHT CLICK", "TURN");
                string distance = Key(isVR ? (hand.IsNew ? "GRIP + STICK" : "RIGHT STICK") : "WHEEL", "NEARER / FARTHER");
                return place + turn + distance + (hand.IsNew ? string.Empty : Key(store, "STORE")) + Key(back, hand.IsNew ? "BACK" : "CANCEL");
            }

            string hint = string.Empty;
            if (pointedItem != null && isWorkshopOpen)
            {
                hint = Key(select, "MOVE") + (chairsAtTable.Count > 0 ? Key("HOLD " + select, "MOVE WITH CHAIRS") : string.Empty) + Key(store, "STORE");
            }
            if (pointedItem != null && pointedItem.TryGetComponent(out PresentationScreen _))
            {
                return hint + Key(isVR ? "TRIGGERS" : "P / N", "CHANGE SLIDE");
            }
            if (hint != string.Empty)
            {
                return hint;
            }

            string change = placedItems.Count == 0 ? Key(isVR ? "LEFT STICK CLICK" : "K", "CHANGE ROOM: " + RoomTemplates.Current.name.ToUpper()) : string.Empty;
            return change + (isWorkshopOpen
                ? Key(isVR ? "RIGHT STICK" : "ARROWS", "BROWSE") + Key(isVR ? "STICK DOWN" : "DOWN", "OPEN") + Key(workshop, "CLOSE WORKSHOP") + Key(isVR ? "MENU" : "M", "SAVE AND LEAVE")
                : Key(workshop, "WORKSHOP") + Key(isVR ? "MENU" : "M", "SAVE AND LEAVE"));
        }

        private static string Key(string button, string action)
        {
            return RoomSetupMenu.Key(button, action);
        }
        #endregion

        #region Hand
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

            PointAt(null);
            PlacableFactoryItem placable = item.GetComponent<PlacableFactoryItem>();
            placable.FinalizePlacement();
            hand.Take(RoomSetupItem.Prepare(placable, inventory.Selected.Category));
            hand.Aim(rig.Pointer, rig.Head.position, 0, 0);
        }

        private void UpdateHand()
        {
            hand.Aim(rig.Pointer, rig.Head.position, input.Turn, input.Distance);
            if (hand.HasJustSnapped)
            {
                sounds.Browse();
            }

            // On a flat screen the item itself shows where the teacher aims.
            if (input.IsVR)
            {
                rig.ShowPointer(hand.Center, hand.CanPlace ? Color.green : Color.red);
            }
            else
            {
                rig.HidePointer();
            }

            if (input.Select)
            {
                if (hand.CanPlace)
                {
                    PlaceHeldItem();
                }
                else
                {
                    sounds.Blocked();
                }
            }
            else if (input.Store && !hand.IsNew)
            {
                hand.Store();
                sounds.Store();
                SaveRoom();
                RefreshMenu();
            }
        }

        private void PlaceHeldItem()
        {
            bool wasNew = hand.IsNew;
            hand.Place();
            sounds.Place();
            SaveRoom();

            // The next copy is ready at once.
            if (wasNew)
            {
                TakeSelectedItem();
            }
            RefreshMenu();
        }

        private void UpdatePointedItem()
        {
            RoomSetupItem item = null;
            Ray pointer = rig.Pointer;
            Vector3 end = pointer.GetPoint(REACH);

            if (Physics.Raycast(pointer, out RaycastHit hit, REACH, ~0, QueryTriggerInteraction.Ignore))
            {
                item = hit.collider.GetComponentInParent<RoomSetupItem>();
                end = hit.point;
            }
            bool isScreen = item != null && item.TryGetComponent(out PresentationScreen _);

            // With the workshop closed, the room is just a room. Only a screen still reacts.
            if (!isWorkshopOpen && !isScreen)
            {
                PointAt(null);
                rig.HidePointer();
                return;
            }
            rig.ShowPointer(end, item != null ? Color.green : Color.white);
            PointAt(item);

            if (item == null)
            {
                return;
            }
            if (isScreen)
            {
                UpdateSlides(item.GetComponent<PresentationScreen>());
            }
            if (!isWorkshopOpen)
            {
                return;
            }

            if (input.Store)
            {
                StorePointedItem();
            }
            else
            {
                UpdatePickUp();
            }
        }

        private void UpdateSlides(PresentationScreen screen)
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

        private void StorePointedItem()
        {
            RoomSetupItem item = pointedItem;
            PointAt(null);
            placedItems.Remove(item);
            item.Item.RemoveItem();
            sounds.Store();
            SaveRoom();
            RefreshMenu();
        }

        // A short press takes the item. Holding the button on a table takes its chairs along.
        private void UpdatePickUp()
        {
            if (input.Select)
            {
                isPressing = true;
                pressTime = Time.time;
            }
            if (!isPressing)
            {
                return;
            }

            if (chairsAtTable.Count == 0 || !input.SelectHeld)
            {
                PickUp(new List<RoomSetupItem>());
            }
            else if (Time.time - pressTime >= HOLD_FOR_GROUP)
            {
                PickUp(chairsAtTable);
            }
        }

        private void PickUp(List<RoomSetupItem> chairs)
        {
            RoomSetupItem item = pointedItem;
            PointAt(null);
            hand.PickUp(item, chairs, rig.Head.position);
            sounds.PickUp();
            RefreshMenu();
        }

        private void PointAt(RoomSetupItem item)
        {
            if (item == pointedItem)
            {
                return;
            }
            if (pointedItem != null)
            {
                pointedItem.Show(RoomSetupItem.Look.Normal);
            }

            pointedItem = item;
            isPressing = false;
            chairsAtTable = new List<RoomSetupItem>();
            if (item == null || !isWorkshopOpen)
            {
                return;
            }

            item.Show(RoomSetupItem.Look.PointedAt);
            if (item.Category != RoomSetupInventory.TABLES)
            {
                return;
            }
            foreach (RoomSetupItem chair in placedItems)
            {
                if (chair.Category == RoomSetupInventory.CHAIRS && TableOf(chair) == item)
                {
                    chairsAtTable.Add(chair);
                }
            }
        }

        // The nearest table, if the chair is close enough to sit at it.
        private RoomSetupItem TableOf(RoomSetupItem chair)
        {
            RoomSetupItem nearest = null;
            float reach = CHAIR_REACH;
            foreach (RoomSetupItem table in placedItems)
            {
                if (table.Category != RoomSetupInventory.TABLES)
                {
                    continue;
                }
                float distance = RoomSnap.DistanceToTable(
                    chair.transform.position, table.transform.position, table.transform.eulerAngles.y, table.Bounds);
                if (distance < reach)
                {
                    reach = distance;
                    nearest = table;
                }
            }
            return nearest;
        }
        #endregion
    }
}
