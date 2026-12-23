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

        public const string CHAIRS = "Chairs";
        public const string TABLES = "Tables";

        // The order on screen. A category that is not listed comes last.
        private static readonly string[] CATEGORY_ORDER = { CHAIRS, TABLES, "Storage", "Boards", "Screens", "Windows" };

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

        /// <summary>True while an item is being chosen, false while a category is</summary>
        public bool IsCategoryOpen { get; private set; }

        /// <summary>
        /// Moves through the menu as in Fallout 4: sideways within a row, down into a category and up out of it.
        /// </summary>
        /// <param name="step">x moves sideways, y is 1 for up and -1 for down</param>
        /// <returns>False if there was nowhere to go</returns>
        public bool Browse(Vector2Int step)
        {
            if (step.y != 0)
            {
                bool isOpening = step.y < 0;
                if (isOpening == IsCategoryOpen)
                {
                    return false;
                }
                IsCategoryOpen = isOpening;
                return true;
            }

            if (IsCategoryOpen)
            {
                if (Items.Count == 1)
                {
                    return false;
                }
                item = Wrap(item + step.x, Items.Count);
            }
            else
            {
                category = Wrap(category + step.x, categories.Count);
                item = 0;
            }
            return true;
        }

        /// <summary>The category of an item, or an empty name for one that is not in the inventory.</summary>
        public string CategoryOf(string id)
        {
            for (int i = 0; i < categories.Count; i++)
            {
                foreach (ItemSO entry in items[i])
                {
                    if (entry.Id == id)
                    {
                        return categories[i];
                    }
                }
            }
            return string.Empty;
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
