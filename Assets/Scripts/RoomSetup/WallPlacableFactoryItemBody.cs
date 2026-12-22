using UnityEngine;

namespace BugFreeProductions.Tools
{
    /// <summary>
    /// Body of an item that hangs on a wall, such as a board, a screen or a window.
    /// It stays where it was hung instead of dropping to the floor.
    /// Its prefab has its back at z = 0 and faces +z.
    /// </summary>
    public class WallPlacableFactoryItemBody : PlacableFactoryItemBody
    {
        [SerializeField, Tooltip("Usual height of the item's lower edge. Placing near it snaps to it")]
        protected float hangHeight = 0.9f;

        public override void FinalizeBody()
        {
            base.FinalizeBody();
            rb.useGravity = false;
            rb.isKinematic = true;
        }

        public float HangHeight { get { return hangHeight; } }
    }
}
