using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;

namespace BugFreeProductions.Tools
{
    /// <summary>
    /// The workshop display, laid out like Fallout 4's: what is in the room along the top, the menu low in
    /// front of the teacher, details of the selection beside it, and the buttons that work right now below.
    /// </summary>
    public class RoomSetupMenu : MonoBehaviour
    {
        private const float WIDTH = 1240;
        private const float UNITS_PER_PIXEL = 0.001f;
        private const float VR_UNITS_PER_PIXEL = 0.00075f;
        private const float DESKTOP_DISTANCE = 0.8f;
        private const float CARD_WIDTH = 170;
        private const float CARD_AREA = 860;
        private const int IN_FRONT = 100;

        private static readonly Color GREEN = new Color(0.35f, 1f, 0.55f);
        private static readonly Color DIM_GREEN = new Color(0.35f, 1f, 0.55f, 0.5f);
        private static readonly Color LINE = new Color(0.35f, 1f, 0.55f, 0.35f);
        private static readonly Color PANEL = new Color(0.02f, 0.07f, 0.04f, 0.8f);
        private static readonly Color CARD = new Color(0.35f, 1f, 0.55f, 0.06f);
        private static readonly Color SELECTED_CARD = new Color(0.35f, 1f, 0.55f, 0.3f);
        private static readonly Color DARK = new Color(0.02f, 0.07f, 0.04f);

        private static TMP_FontAsset font;

        private Transform head;
        private Camera headCamera;
        private bool isVR;
        private RoomSetupInventory inventory;

        // Drawn over the room, so furniture and walls near the teacher never hide the menu
        private Material panelMaterial;
        private Material textMaterial;

        private RectTransform root;
        private GameObject summaryPanel;
        private GameObject menuPanel;
        private RectTransform categoryRow;
        private RectTransform cardRow;
        private TMP_Text roomName;
        private TMP_Text summary;
        private TMP_Text title;
        private TMP_Text details;
        private TMP_Text hints;
        private float fittedAspect;

        public void Build(Transform aHead, bool aIsVR, RoomSetupInventory anInventory)
        {
            head = aHead;
            headCamera = head.GetComponent<Camera>();
            isVR = aIsVR;
            inventory = anInventory;

            Canvas canvas = gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.sortingOrder = IN_FRONT;
            root = (RectTransform)transform;
            root.sizeDelta = new Vector2(WIDTH, 440);
            root.localScale = Vector3.one * VR_UNITS_PER_PIXEL;

            Vector2 top = new Vector2(0.5f, 1);
            Vector2 bottom = new Vector2(0.5f, 0);

            RectTransform summaryBar = AddPanel(root, "Summary", new Vector2(0, -20), new Vector2(WIDTH, 46), PANEL, top);
            summaryPanel = summaryBar.gameObject;
            roomName = AddText(summaryBar, "Room", new Vector2(-WIDTH / 2 + 220, 0), new Vector2(400, 46), 26, GREEN, TextAlignmentOptions.Left);
            summary = AddText(summaryBar, "Counts", new Vector2(WIDTH / 2 - 420, 0), new Vector2(800, 46), 22, GREEN, TextAlignmentOptions.Right);

            RectTransform hintBar = AddPanel(root, "Buttons", new Vector2(0, 20), new Vector2(WIDTH, 46), PANEL, bottom);
            hints = AddText(hintBar, "Text", Vector2.zero, new Vector2(WIDTH - 30, 46), 21, GREEN, TextAlignmentOptions.Center);

            RectTransform menu = AddPanel(root, "Menu", new Vector2(0, 74), new Vector2(WIDTH, 262), PANEL, bottom);
            menuPanel = menu.gameObject;
            categoryRow = AddPanel(menu, "Categories", new Vector2(-(WIDTH - CARD_AREA) / 2, 105), new Vector2(CARD_AREA, 40), Color.clear);
            AddPanel(menu, "Line", new Vector2(-(WIDTH - CARD_AREA) / 2, 80), new Vector2(CARD_AREA - 40, 2), LINE);
            cardRow = AddPanel(menu, "Items", new Vector2(-(WIDTH - CARD_AREA) / 2, -26), new Vector2(CARD_AREA, 200), Color.clear);

            float detailX = CARD_AREA / 2;
            AddPanel(menu, "Divider", new Vector2(detailX - (WIDTH - CARD_AREA) / 2, 0), new Vector2(2, 222), LINE);
            title = AddText(menu, "Title", new Vector2(detailX, 84), new Vector2(WIDTH - CARD_AREA - 50, 60), 30, GREEN, TextAlignmentOptions.Left);
            details = AddText(menu, "Details", new Vector2(detailX, -36), new Vector2(WIDTH - CARD_AREA - 50, 170), 22, GREEN, TextAlignmentOptions.TopLeft);

            Follow(1);
        }

        private void OnDestroy()
        {
            Destroy(panelMaterial);
            Destroy(textMaterial);
        }

        private void LateUpdate()
        {
            Follow(1 - Mathf.Exp(-6 * Time.deltaTime));
        }

        /// <param name="isOpen">False hides everything but the buttons</param>
        /// <param name="isMenuInUse">False while furniture from the room is being moved</param>
        /// <param name="countInRoom">Gives how many of an item stand in the room, or of a whole category without an id</param>
        /// <param name="size">Size of the item in hand</param>
        public void Show(bool isOpen, bool isMenuInUse, string aRoomName, System.Func<string, string, int> countInRoom, Vector3 size)
        {
            summaryPanel.SetActive(isOpen);
            menuPanel.SetActive(isMenuInUse);

            roomName.text = aRoomName.ToUpperInvariant();
            summary.text = string.Empty;
            foreach (string category in inventory.Categories)
            {
                summary.text += $"{category.ToUpperInvariant()}  <b>{countInRoom(category, null)}</b>     ";
            }
            summary.text = summary.text.TrimEnd();

            ShowCategories();
            ShowItems();

            string selected = inventory.Categories[inventory.CategoryIndex];
            if (inventory.IsCategoryOpen)
            {
                string id = inventory.Selected.Id;
                title.text = $"<b>{inventory.Selected.name.ToUpperInvariant()}</b>";
                details.text = $"WIDTH   <b>{size.x:0.0} m</b>\nDEPTH   <b>{size.z:0.0} m</b>\nHEIGHT   <b>{size.y:0.0} m</b>\nIN ROOM   <b>{countInRoom(selected, id)}</b>";
            }
            else
            {
                title.text = $"<b>{selected.ToUpperInvariant()}</b>";
                details.text = $"TO CHOOSE FROM   <b>{inventory.Items.Count}</b>\nIN ROOM   <b>{countInRoom(selected, null)}</b>";
            }
        }

        public void ShowHints(string text)
        {
            if (hints.text != text)
            {
                hints.text = text;
            }
        }

        public static string Key(string button, string action)
        {
            return $"   <b>{button})</b> {action}   ";
        }

        public static string Warning(string text)
        {
            return $"   <color=#FF6A55><b>{text}</b></color>   ";
        }

        // The level in use has a filled selection. The category above an open item is only outlined.
        private void ShowCategories()
        {
            Clear(categoryRow);
            float width = (CARD_AREA - 40) / inventory.Categories.Count;
            for (int i = 0; i < inventory.Categories.Count; i++)
            {
                bool isSelected = i == inventory.CategoryIndex;
                bool isFilled = isSelected && !inventory.IsCategoryOpen;
                Vector2 position = new Vector2((i + 0.5f) * width - (CARD_AREA - 40) / 2, 0);
                RectTransform tab = AddPanel(categoryRow, "Category", position, new Vector2(width - 10, 36), isFilled ? GREEN : Color.clear);
                if (isSelected && !isFilled)
                {
                    AddFrame(tab, 2, GREEN);
                }

                string name = inventory.Categories[i].ToUpperInvariant();
                AddText(tab, "Name", Vector2.zero, tab.sizeDelta, 24, isFilled ? DARK : isSelected ? GREEN : DIM_GREEN, TextAlignmentOptions.Center)
                    .text = isSelected ? $"<b>{name}</b>" : name;
            }
        }

        private void ShowItems()
        {
            Clear(cardRow);
            for (int i = 0; i < inventory.Items.Count; i++)
            {
                bool isSelected = inventory.IsCategoryOpen && i == inventory.ItemIndex;
                ItemSO item = inventory.Items[i];
                Vector2 position = new Vector2((i - (inventory.Items.Count - 1) / 2f) * (CARD_WIDTH + 24), 0);
                RectTransform card = AddPanel(cardRow, "Item", position, new Vector2(CARD_WIDTH, 184), isSelected ? SELECTED_CARD : CARD);
                AddFrame(card, isSelected ? 3 : 1, isSelected ? GREEN : LINE);

                Color picture = new Color(1, 1, 1, inventory.IsCategoryOpen && !isSelected ? 0.45f : 1);
                Image image = AddPanel(card, "Picture", new Vector2(0, 18), new Vector2(130, 130), picture).GetComponent<Image>();
                image.sprite = item.Sprite;
                image.preserveAspect = true;

                AddText(card, "Name", new Vector2(0, -70), new Vector2(CARD_WIDTH - 8, 30), 19, isSelected ? GREEN : DIM_GREEN, TextAlignmentOptions.Center)
                    .text = item.name;
            }
        }

        private static void Clear(RectTransform row)
        {
            foreach (Transform child in row)
            {
                // Hidden first: it is only destroyed when the frame ends.
                child.gameObject.SetActive(false);
                Destroy(child.gameObject);
            }
        }

        // In a headset the menu stays low in front of the teacher and catches up smoothly, so it does not
        // feel stuck to the face. On a flat screen it is part of the screen.
        private void Follow(float amount)
        {
            if (!isVR)
            {
                FitScreen();
                transform.SetPositionAndRotation(head.position + head.forward * DESKTOP_DISTANCE, head.rotation);
                return;
            }

            Vector3 position = head.position + RoomShape.Direction(head.eulerAngles.y) * 0.85f + Vector3.down * 0.36f;
            Quaternion rotation = Quaternion.LookRotation(position - head.position, Vector3.up);
            transform.position = Vector3.Lerp(transform.position, position, amount);
            transform.rotation = Quaternion.Slerp(transform.rotation, rotation, amount);
        }

        // Covers the whole view, and gets smaller where the bars would be wider than the window.
        private void FitScreen()
        {
            if (Mathf.Approximately(fittedAspect, headCamera.aspect))
            {
                return;
            }
            fittedAspect = headCamera.aspect;

            float height = 2 * DESKTOP_DISTANCE * Mathf.Tan(headCamera.fieldOfView / 2 * Mathf.Deg2Rad);
            float width = height * fittedAspect;
            float scale = Mathf.Min(UNITS_PER_PIXEL, width / (WIDTH + 40));
            root.localScale = Vector3.one * scale;
            root.sizeDelta = new Vector2(width, height) / scale;
        }

        private void AddFrame(RectTransform panel, float thickness, Color color)
        {
            Vector2 size = panel.sizeDelta;
            AddPanel(panel, "Top", new Vector2(0, (size.y - thickness) / 2), new Vector2(size.x, thickness), color);
            AddPanel(panel, "Bottom", new Vector2(0, (thickness - size.y) / 2), new Vector2(size.x, thickness), color);
            AddPanel(panel, "Left", new Vector2((thickness - size.x) / 2, 0), new Vector2(thickness, size.y), color);
            AddPanel(panel, "Right", new Vector2((size.x - thickness) / 2, 0), new Vector2(thickness, size.y), color);
        }

        private RectTransform AddPanel(Transform parent, string name, Vector2 position, Vector2 size, Color color)
        {
            return AddPanel(parent, name, position, size, color, new Vector2(0.5f, 0.5f));
        }

        /// <param name="anchor">The point of the parent that the same point of the panel is placed from</param>
        private RectTransform AddPanel(Transform parent, string name, Vector2 position, Vector2 size, Color color, Vector2 anchor)
        {
            Image image = new GameObject(name).AddComponent<Image>();
            image.color = color;
            if (panelMaterial == null)
            {
                panelMaterial = DrawnOverRoom(image.defaultMaterial);
            }
            image.material = panelMaterial;
            image.raycastTarget = false;
            return Place(image.rectTransform, parent, position, size, anchor);
        }

        private TMP_Text AddText(Transform parent, string name, Vector2 position, Vector2 size, float fontSize, Color color, TextAlignmentOptions alignment)
        {
            TextMeshProUGUI text = new GameObject(name).AddComponent<TextMeshProUGUI>();
            UseFont(text);
            text.fontSize = fontSize;
            text.color = color;
            text.alignment = alignment;
            text.raycastTarget = false;
            Place(text.rectTransform, parent, position, size, new Vector2(0.5f, 0.5f));
            return text;
        }

        // Without the narrow font, the text keeps TextMesh Pro's own.
        private void UseFont(TMP_Text text)
        {
            if (font == null)
            {
                Font file = Resources.Load<Font>("RoomSetupLook/RobotoCondensed");
                font = file != null ? TMP_FontAsset.CreateFontAsset(file) : null;
            }
            if (font != null)
            {
                text.font = font;
            }
            if (textMaterial == null)
            {
                textMaterial = DrawnOverRoom(text.fontSharedMaterial);
            }
            text.fontSharedMaterial = textMaterial;
        }

        private static Material DrawnOverRoom(Material material)
        {
            Material copy = new Material(material);
            copy.SetInt("unity_GUIZTestMode", (int)CompareFunction.Always);
            return copy;
        }

        private static RectTransform Place(RectTransform rect, Transform parent, Vector2 position, Vector2 size, Vector2 anchor)
        {
            rect.SetParent(parent, false);
            rect.anchorMin = anchor;
            rect.anchorMax = anchor;
            rect.pivot = anchor;
            rect.sizeDelta = size;
            rect.anchoredPosition = position;
            return rect;
        }
    }
}
