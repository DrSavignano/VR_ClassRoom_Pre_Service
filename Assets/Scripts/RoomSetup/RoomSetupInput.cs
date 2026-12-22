using UnityEngine;
using UnityEngine.XR;

namespace BugFreeProductions.Tools
{
    /// <summary>
    /// What the teacher asked for this frame, from the Quest controllers,
    /// or from a keyboard and mouse when no headset is running.
    /// </summary>
    public class RoomSetupInput
    {
        private const float STICK_THRESHOLD = 0.6f;
        private const float FIRST_REPEAT = 0.4f;
        private const float NEXT_REPEAT = 0.18f;

        private Vector2Int heldBrowse;
        private float nextBrowseTime;
        private int heldTurn;
        private float nextTurnTime;

        public RoomSetupInput()
        {
            IsVR = XRSettings.isDeviceActive || Application.platform == RuntimePlatform.Android;
        }

        public bool IsVR { get; }

        /// <summary>Place the item in hand, or pick up the item pointed at</summary>
        public bool Select { get; private set; }
        /// <summary>Put away the item in hand, or the item pointed at</summary>
        public bool PutAway { get; private set; }
        public bool ToggleInventory { get; private set; }
        public bool NextSlide { get; private set; }
        public bool PreviousSlide { get; private set; }
        public bool Leave { get; private set; }

        /// <summary>One step through the inventory: x is the item, y is the category</summary>
        public Vector2Int Browse { get; private set; }
        /// <summary>One turning step, -1, 0 or 1</summary>
        public int Turn { get; private set; }
        public Vector2 Walk { get; private set; }
        /// <summary>Mouse movement. Always zero in a headset</summary>
        public Vector2 Look { get; private set; }

        public void Read()
        {
            if (IsVR)
            {
                ReadControllers();
            }
            else
            {
                ReadKeyboardAndMouse();
            }
        }

        private void ReadControllers()
        {
            Select = OVRInput.GetDown(OVRInput.Button.SecondaryIndexTrigger);
            PutAway = OVRInput.GetDown(OVRInput.Button.Two);
            ToggleInventory = OVRInput.GetDown(OVRInput.Button.Four);
            NextSlide = OVRInput.GetDown(OVRInput.Button.One);
            PreviousSlide = OVRInput.GetDown(OVRInput.Button.Three);
            Leave = OVRInput.GetDown(OVRInput.Button.Start);

            Vector2 left = OVRInput.Get(OVRInput.Axis2D.PrimaryThumbstick);
            Vector2 right = OVRInput.Get(OVRInput.Axis2D.SecondaryThumbstick);

            Walk = left.magnitude > 0.15f ? left : Vector2.zero;
            Browse = RepeatBrowse(left);
            Turn = RepeatTurn(right.x);
        }

        private void ReadKeyboardAndMouse()
        {
            Select = Input.GetMouseButtonDown(0);
            PutAway = Input.GetMouseButtonDown(1) || Input.GetKeyDown(KeyCode.Delete);
            ToggleInventory = Input.GetKeyDown(KeyCode.Tab);
            NextSlide = Input.GetKeyDown(KeyCode.N);
            PreviousSlide = Input.GetKeyDown(KeyCode.P);
            Leave = Input.GetKeyDown(KeyCode.M);

            Browse = new Vector2Int(
                Pressed(KeyCode.RightArrow) - Pressed(KeyCode.LeftArrow),
                Pressed(KeyCode.UpArrow) - Pressed(KeyCode.DownArrow));

            int scroll = Input.mouseScrollDelta.y > 0 ? 1 : Input.mouseScrollDelta.y < 0 ? -1 : 0;
            Turn = Mathf.Clamp(Pressed(KeyCode.E) - Pressed(KeyCode.Q) + scroll, -1, 1);

            Walk = new Vector2(
                Held(KeyCode.D) - Held(KeyCode.A),
                Held(KeyCode.W) - Held(KeyCode.S));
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
            return ShouldStep(isNew, step != Vector2Int.zero, ref nextBrowseTime) ? step : Vector2Int.zero;
        }

        private int RepeatTurn(float stick)
        {
            int step = stick > STICK_THRESHOLD ? 1 : stick < -STICK_THRESHOLD ? -1 : 0;
            bool isNew = step != heldTurn;
            heldTurn = step;
            return ShouldStep(isNew, step != 0, ref nextTurnTime) ? step : 0;
        }

        private static bool ShouldStep(bool isNew, bool isPushed, ref float nextTime)
        {
            if (!isPushed || (!isNew && Time.time < nextTime))
            {
                return false;
            }
            nextTime = Time.time + (isNew ? FIRST_REPEAT : NEXT_REPEAT);
            return true;
        }

        private static int Pressed(KeyCode key) { return Input.GetKeyDown(key) ? 1 : 0; }
        private static int Held(KeyCode key) { return Input.GetKey(key) ? 1 : 0; }
    }
}
