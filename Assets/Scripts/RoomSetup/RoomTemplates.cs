using System.Collections.Generic;
using UnityEngine;

namespace BugFreeProductions.Tools
{
    /// <summary>
    /// The blank rooms a teacher can start from in room setup. Corners are listed on the floor, in meters,
    /// around the middle of the room (x is across, z is the depth).
    /// </summary>
    public static class RoomTemplates
    {
        public struct Template
        {
            public string name;
            public float height;
            public Vector3[] corners;
        }

        /// <summary>Index of the template used when a room has no saved walls yet</summary>
        public static int Selected = 0;

        /// <summary>True for the one scene load after the teacher switched rooms, so saved walls are ignored</summary>
        public static bool IsChanging;

        public static readonly IReadOnlyList<Template> All = new List<Template>
        {
            Rectangle("Classroom", 9f, 7f, 3.2f),
            Rectangle("Large Classroom", 12f, 9f, 3.4f),
            Rectangle("Lecture Hall", 18f, 12f, 4.2f),
            // An L: the open learning space with a side wing, for stations and group work.
            new Template
            {
                name = "L-Shaped Learning Space",
                height = 3.6f,
                corners = new[]
                {
                    new Vector3(-8f, 0, -6f), new Vector3(-8f, 0, 6f), new Vector3(0f, 0, 6f),
                    new Vector3(0f, 0, 0f), new Vector3(8f, 0, 0f), new Vector3(8f, 0, -6f)
                }
            }
        };

        public static Template Current
        {
            get { return All[Mathf.Clamp(Selected, 0, All.Count - 1)]; }
        }

        public static void Next()
        {
            Selected = (Selected + 1) % All.Count;
        }

        private static Template Rectangle(string name, float width, float depth, float height)
        {
            float x = width / 2;
            float z = depth / 2;
            return new Template
            {
                name = name,
                height = height,
                corners = new[] { new Vector3(-x, 0, -z), new Vector3(-x, 0, z), new Vector3(x, 0, z), new Vector3(x, 0, -z) }
            };
        }
    }
}
