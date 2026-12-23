using UnityEngine;
using UnityEngine.XR;

namespace BugFreeProductions.Tools
{
    /// <summary>
    /// What the teacher asked for this frame, from the Quest controllers,
    /// or from a keyboard and mouse when no headset is running. The buttons follow Fallout 4's workshop.
    /// </summary>
    public class RoomSetupInput
    {
        private const float STICK_THRESHOLD = 0.6f;
        private const float FIRST_REPEAT = 0.4f;
        private const float NEXT_BROWSE = 0.18f;
        private const float FIRST_TURN_REPEAT = 0.25f;
        private const float NEXT_TURN = 0.1f;
        private const float SCROLL_STEP = 0.4f;
        private const float STICK_DISTANCE_SPEED = 3f;

        private Vector2Int heldBrowse;
        private float nextBrowseTime;
        private int heldTurn;
        private float nextTurnTime;
        private int heldBodyTurn;
        private float nextBodyTurnTime;

        public RoomSetupInput()
        {
            IsVR = (UnityEngine.XR.Management.XRGeneralSettings.Instance != null && UnityEngine.XR.Management.XRGeneralSettings.Instance.Manager != null && UnityEngine.XR.Management.XRGeneralSettings.Instance.Manager.activeLoader != null) || Application.platform == RuntimePlatform.Android;
        }

        public bool IsVR { get; }

        /// <summary>Place the item in hand, or pick up the item pointed at</summary>
        public bool Select { get; private set; }
        /// <summary>The select button is still down</summary>
        public bool SelectHeld { get; private set; }
        /// <summary>Cancel, or go back one level</summary>
        public bool Back { get; private set; }
        /// <summary>Put an item away</summary>
        public bool Store { get; private set; }
        public bool ToggleWorkshop { get; private set; }
        public bool NextSlide { get; private set; }
        public bool PreviousSlide { get; private set; }
        public bool Leave { get; private set; }
        /// <summary>Switch to the next blank room, while the room is still empty</summary>
        public bool ChangeRoom { get; private set; }

        /// <summary>One step through the menu: x is sideways, y is up or down a level</summary>
        public Vector2Int Browse { get; private set; }
        /// <summary>One turning step of the item in hand, -1, 0 or 1. Repeats while the button is held</summary>
        public int Turn { get; private set; }
        /// <summary>One turning step of the teacher. Always zero with a mouse</summary>
        public int BodyTurn { get; private set; }
        /// <summary>Meters to move the item in hand away from the teacher</summary>
        public float Distance { get; private set; }
        public Vector2 Walk { get; private set; }
        public bool Run { get; private set; }
        /// <summary>Mouse movement. Always zero in a headset</summary>
        public Vector2 Look { get; private set; }

        /// <param name="canBrowse">True while the menu is in use. The right stick turns the teacher otherwise</param>
        public void Read(bool canBrowse)
        {
            if (IsVR)
            {
                ReadControllers(canBrowse);
            }
            else
            {
                ReadKeyboardAndMouse();
            }
        }

        private void ReadControllers(bool canBrowse)
        {
            Select = OVRInput.GetDown(OVRInput.Button.One);
            SelectHeld = OVRInput.Get(OVRInput.Button.One);
            Back = OVRInput.GetDown(OVRInput.Button.Two);
            Store = OVRInput.GetDown(OVRInput.Button.Three);
            ToggleWorkshop = OVRInput.GetDown(OVRInput.Button.Four);
            NextSlide = OVRInput.GetDown(OVRInput.Button.SecondaryIndexTrigger);
            PreviousSlide = OVRInput.GetDown(OVRInput.Button.PrimaryIndexTrigger);
            Leave = OVRInput.GetDown(OVRInput.Button.Start);
            ChangeRoom = OVRInput.GetDown(OVRInput.Button.PrimaryThumbstick);

            Turn = RepeatTurn(
                (OVRInput.Get(OVRInput.Button.SecondaryIndexTrigger) ? 1 : 0) -
                (OVRInput.Get(OVRInput.Button.PrimaryIndexTrigger) ? 1 : 0));

            Vector2 left = OVRInput.Get(OVRInput.Axis2D.PrimaryThumbstick);
            Walk = left.magnitude > 0.15f ? left : Vector2.zero;

            Vector2 right = OVRInput.Get(OVRInput.Axis2D.SecondaryThumbstick);
            bool isBrowsing = canBrowse && !OVRInput.Get(OVRInput.Button.SecondaryHandTrigger);
            Browse = RepeatBrowse(isBrowsing ? right : Vector2.zero);
            BodyTurn = RepeatBodyTurn(isBrowsing ? 0 : right.x);
            Distance = !isBrowsing && Mathf.Abs(right.y) > STICK_THRESHOLD ? right.y * STICK_DISTANCE_SPEED * Time.deltaTime : 0;
        }

        private void ReadKeyboardAndMouse()
        {
            Select = Input.GetKeyDown(KeyCode.E);
            SelectHeld = Input.GetKey(KeyCode.E);
            Back = Input.GetKeyDown(KeyCode.Tab);
            Store = Input.GetKeyDown(KeyCode.R) || Input.GetKeyDown(KeyCode.Delete);
            ToggleWorkshop = Input.GetKeyDown(KeyCode.V);
            NextSlide = Input.GetKeyDown(KeyCode.N);
            PreviousSlide = Input.GetKeyDown(KeyCode.P);
            Leave = Input.GetKeyDown(KeyCode.M);
            ChangeRoom = Input.GetKeyDown(KeyCode.K);

            int down = Pressed(KeyCode.DownArrow) + Pressed(KeyCode.Return);
            Browse = new Vector2Int(
                Pressed(KeyCode.RightArrow) - Pressed(KeyCode.LeftArrow),
                Mathf.Clamp(Pressed(KeyCode.UpArrow) - down, -1, 1));

            Turn = RepeatTurn((Input.GetMouseButton(1) ? 1 : 0) - (Input.GetMouseButton(0) ? 1 : 0));
            Distance = Mathf.Clamp(Input.mouseScrollDelta.y, -3, 3) * SCROLL_STEP;

            Walk = new Vector2(
                Held(KeyCode.D) - Held(KeyCode.A),
                Held(KeyCode.W) - Held(KeyCode.S));
            Run = Input.GetKey(KeyCode.LeftShift);
            Look = new Vector2(Input.GetAxis("Mouse X"), Input.GetAxis("Mouse Y"));
        }

        // A stick pushed and held steps once, then keeps stepping after a short wait.
        private Vector2Int RepeatBrowse(Vector2 stick)
        {
            Vector2Int step = Vector2Int.zero;
            if (stick.magnitude > STICK_THRESHOLD)
            {
                step = Mathf.Abs(stick.x) > Mathf.Abs(stick.y)
                    ? new Vector2Int(stick.x > 0 ? 1 : -1, 0)
                    : new Vector2Int(0, stick.y > 0 ? 1 : -1);
            }

            bool isNew = step != heldBrowse;
            heldBrowse = step;
            return ShouldStep(isNew, step != Vector2Int.zero, FIRST_REPEAT, NEXT_BROWSE, ref nextBrowseTime) ? step : Vector2Int.zero;
        }

        private int RepeatTurn(int step)
        {
            bool isNew = step != heldTurn;
            heldTurn = step;
            return ShouldStep(isNew, step != 0, FIRST_TURN_REPEAT, NEXT_TURN, ref nextTurnTime) ? step : 0;
        }

        private int RepeatBodyTurn(float stick)
        {
            int step = stick > STICK_THRESHOLD ? 1 : stick < -STICK_THRESHOLD ? -1 : 0;
            bool isNew = step != heldBodyTurn;
            heldBodyTurn = step;
            return ShouldStep(isNew, step != 0, FIRST_REPEAT, FIRST_REPEAT, ref nextBodyTurnTime) ? step : 0;
        }

        private static bool ShouldStep(bool isNew, bool isPushed, float first, float next, ref float nextTime)
        {
            if (!isPushed || (!isNew && Time.time < nextTime))
            {
                return false;
            }
            nextTime = Time.time + (isNew ? first : next);
            return true;
        }

        private static int Pressed(KeyCode key) { return Input.GetKeyDown(key) ? 1 : 0; }
        private static int Held(KeyCode key) { return Input.GetKey(key) ? 1 : 0; }
    }
}
