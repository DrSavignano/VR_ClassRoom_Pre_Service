using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;

namespace BugFreeProductions.Tools
{
    /// <summary>
    /// The inventory bar that floats low in front of the teacher: categories on top, the items of the
    /// selected category below, and the buttons that work right now. Shrinks to the button line when closed.
    /// </summary>
    public class RoomSetupMenu : MonoBehaviour
    {
        private const float WIDTH = 900;
        private const float UNITS_PER_PIXEL = 0.001f;
        private const float CARD_WIDTH = 210;
        private const int IN_FRONT = 100;

        private static readonly Color GREEN = new Color(0.35f, 1f, 0.55f);
        private static readonly Color DIM_GREEN = new Color(0.35f, 1f, 0.55f, 0.45f);
        private static readonly Color PANEL = new Color(0.02f, 0.07f, 0.04f, 0.88f);
        private static readonly Color CARD = new Color(0.35f, 1f, 0.55f, 0.08f);
        private static readonly Color SELECTED_CARD = new Color(0.35f, 1f, 0.55f, 0.28f);

        private Transform head;
        private bool isVR;
        private RoomSetupInventory inventory;

        // Drawn over the room, so furniture and walls near the teacher never hide the bar
        private Material panelMaterial;
        private Material textMaterial;

        private GameObject itemPanel;
        private RectTransform cardRow;
        private TMP_Text hints;
        private readonly List<TMP_Text> categoryLabels = new List<TMP_Text>();
        private readonly List<GameObject> cards = new List<GameObject>();

        public void Build(Transform aHead, bool aIsVR, RoomSetupInventory anInventory)
        {
            head = aHead;
            isVR = aIsVR;
            inventory = anInventory;

            Canvas canvas = gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.sortingOrder = IN_FRONT;
            RectTransform root = (RectTransform)transform;
            root.sizeDelta = new Vector2(WIDTH, 400);
            root.localScale = Vector3.one * UNITS_PER_PIXEL;

            RectTransform hintBar = AddPanel(root, "Buttons", new Vector2(0, -172), new Vector2(WIDTH, 56), PANEL);
            hints = AddText(hintBar, "Text", Vector2.zero, new Vector2(WIDTH - 30, 56), 22, GREEN);

            RectTransform panel = AddPanel(root, "Inventory", new Vector2(0, 30), new Vector2(WIDTH, 336), PANEL);
            itemPanel = panel.gameObject;

            float tabWidth = WIDTH / inventory.Categories.Count;
            for (int i = 0; i < inventory.Categories.Count; i++)
            {
                Vector2 position = new Vector2((i + 0.5f) * tabWidth - WIDTH / 2, 140);
                categoryLabels.Add(AddText(panel, inventory.Categories[i], position, new Vector2(tabWidth, 40), 26, GREEN));
                categoryLabels[i].text = inventory.Categories[i].ToUpperInvariant();
            }
            AddPanel(panel, "Line", new Vector2(0, 114), new Vector2(WIDTH - 40, 2), DIM_GREEN);

            cardRow = AddPanel(panel, "Items", new Vector2(0, -26), new Vector2(WIDTH, 260), Color.clear);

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

        /// <summary>
        /// Shows the current selection.
        /// </summary>
        /// <param name="countInRoom">Gives how many of an item are already placed</param>
        public void ShowInventory(bool isOpen, System.Func<string, int> countInRoom)
        {
            itemPanel.SetActive(isOpen);
            if (!isOpen)
            {
                return;
            }

            for (int i = 0; i < categoryLabels.Count; i++)
            {
                bool isSelected = i == inventory.CategoryIndex;
                categoryLabels[i].color = isSelected ? GREEN : DIM_GREEN;
                categoryLabels[i].fontStyle = isSelected ? FontStyles.Bold : FontStyles.Normal;
            }

            foreach (GameObject card in cards)
            {
                Destroy(card);
            }
            cards.Clear();

            for (int i = 0; i < inventory.Items.Count; i++)
            {
                float x = (i - (inventory.Items.Count - 1) / 2f) * (CARD_WIDTH + 16);
                AddCard(inventory.Items[i], x, i == inventory.ItemIndex, countInRoom(inventory.Items[i].Id));
            }
        }

        public void ShowHints(string text)
        {
            if (hints.text != text)
            {
                hints.text = text;
            }
        }

        private void AddCard(ItemSO item, float x, bool isSelected, int count)
        {
            RectTransform card = AddPanel(cardRow, item.name, new Vector2(x, 0), new Vector2(CARD_WIDTH, 240),
                isSelected ? SELECTED_CARD : CARD);
            cards.Add(card.gameObject);

            RectTransform picture = AddPanel(card, "Picture", new Vector2(0, 38), new Vector2(150, 150), Color.white);
            Image image = picture.GetComponent<Image>();
            image.sprite = item.Sprite;
            image.preserveAspect = true;

            AddText(card, "Name", new Vector2(0, -62), new Vector2(CARD_WIDTH - 10, 50), 20, GREEN).text = item.name;
            AddText(card, "Count", new Vector2(0, -101), new Vector2(CARD_WIDTH - 10, 26), 18, DIM_GREEN).text =
                "In room: " + count;
        }

        // Stays low in front of the teacher and catches up smoothly, so it does not feel stuck to the face.
        private void Follow(float amount)
        {
            float distance = isVR ? 0.85f : 0.8f;
            float drop = isVR ? 0.42f : 0.24f;

            Vector3 forward = isVR ? RoomShape.Direction(head.eulerAngles.y) : head.forward;
            Vector3 down = isVR ? Vector3.down : -head.up;
            Vector3 position = head.position + forward * distance + down * drop;
            Quaternion rotation = Quaternion.LookRotation(position - head.position, isVR ? Vector3.up : head.up);

            // On a flat screen the bar is part of the screen, so any lag would look like shaking.
            float step = isVR ? amount : 1;
            transform.position = Vector3.Lerp(transform.position, position, step);
            transform.rotation = Quaternion.Slerp(transform.rotation, rotation, step);
        }

        private RectTransform AddPanel(Transform parent, string name, Vector2 position, Vector2 size, Color color)
        {
            Image image = new GameObject(name).AddComponent<Image>();
            image.color = color;
            if (panelMaterial == null)
            {
                panelMaterial = DrawnOverRoom(image.defaultMaterial);
            }
            image.material = panelMaterial;
            image.raycastTarget = false;
            return Place(image.rectTransform, parent, position, size);
        }

        private TMP_Text AddText(Transform parent, string name, Vector2 position, Vector2 size, float fontSize, Color color)
        {
            TextMeshProUGUI text = new GameObject(name).AddComponent<TextMeshProUGUI>();
            if (textMaterial == null)
            {
                textMaterial = DrawnOverRoom(text.fontSharedMaterial);
            }
            text.fontSharedMaterial = textMaterial;
            text.fontSize = fontSize;
            text.color = color;
            text.alignment = TextAlignmentOptions.Center;
            text.raycastTarget = false;
            Place(text.rectTransform, parent, position, size);
            return text;
        }

        private static Material DrawnOverRoom(Material material)
        {
            Material copy = new Material(material);
            copy.SetInt("unity_GUIZTestMode", (int)CompareFunction.Always);
            return copy;
        }

        private static RectTransform Place(RectTransform rect, Transform parent, Vector2 position, Vector2 size)
        {
            rect.SetParent(parent, false);
            rect.sizeDelta = size;
            rect.anchoredPosition = position;
            return rect;
        }
    }
}
