using System;
using System.Collections.Generic;
using UnityEngine;

namespace BugFreeProductions.Tools
{
    /// <summary>
    /// The items a teacher can add in the setup room, grouped by category, and which one is selected.
    /// Items are the ItemSO assets in Resources/RoomSetupItems. The asset's name is the name on screen.
    /// </summary>
    public class RoomSetupInventory
    {
        private const string ITEM_FOLDER = "RoomSetupItems";

        // The order on screen. A category that is not listed comes last.
        private static readonly string[] CATEGORY_ORDER = { "Chairs", "Tables", "Boards", "Screens", "Windows" };

        private readonly List<string> categories = new List<string>();
        private readonly List<List<ItemSO>> items = new List<List<ItemSO>>();
        private int category = 0;
        private int item = 0;

        public RoomSetupInventory() : this(Resources.LoadAll<ItemSO>(ITEM_FOLDER)) { }

        public RoomSetupInventory(IEnumerable<ItemSO> allItems)
        {
            List<ItemSO> sorted = new List<ItemSO>(allItems);
            sorted.Sort((a, b) =>
            {
                int byCategory = CategoryRank(a.Category).CompareTo(CategoryRank(b.Category));
                return byCategory != 0 ? byCategory : string.CompareOrdinal(a.name, b.name);
            });

            foreach (ItemSO entry in sorted)
            {
                int index = categories.IndexOf(entry.Category);
                if (index < 0)
                {
                    index = categories.Count;
                    categories.Add(entry.Category);
                    items.Add(new List<ItemSO>());
                }
                items[index].Add(entry);
            }
        }

        public List<string> Categories { get { return categories; } }
        public int CategoryIndex { get { return category; } }
        public List<ItemSO> Items { get { return items[category]; } }
        public int ItemIndex { get { return item; } }
        public ItemSO Selected { get { return items[category][item]; } }

        /// <summary>
        /// Moves the selection. Going past the last item of a category continues in the next category.
        /// </summary>
        /// <param name="step">x moves between items, y moves between categories (up is the previous one)</param>
        public void Browse(Vector2Int step)
        {
            if (step.y != 0)
            {
                category = Wrap(category - step.y, categories.Count);
                item = 0;
            }
            else if (step.x != 0)
            {
                item += step.x;
                if (item < 0)
                {
                    category = Wrap(category - 1, categories.Count);
                    item = Items.Count - 1;
                }
                else if (item >= Items.Count)
                {
                    category = Wrap(category + 1, categories.Count);
                    item = 0;
                }
            }
        }

        private static int Wrap(int index, int count)
        {
            return (index + count) % count;
        }

        private static int CategoryRank(string name)
        {
            int rank = Array.IndexOf(CATEGORY_ORDER, name);
            return rank < 0 ? CATEGORY_ORDER.Length : rank;
        }
    }
}
