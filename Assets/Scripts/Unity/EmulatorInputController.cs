using ByteDance.PICO.OpenXR;
using UnityEngine;
using UnityEngine.InputSystem.Controls;
using UnityEngine.InputSystem.XR;

namespace LastCrate
{
    public sealed class EmulatorInputController : MonoBehaviour
    {
        public CarriagePresenter board;
        public Transform aimPose, beam;
        public Collider undoButton, resetButton, nextButton, turnLeftButton, turnRightButton, minusButton, plusButton;
        Collider[] buttonColliders;
        Collider hovered;
        TextMesh levelButtonLabel;
        bool locked, cycling, focused = true;
        int previous;
        const int Trigger=1, Cancel=2, Next=4, Prev=8, Left=16, Right=32,
                  Minus=64, Plus=128, Undo=256, Reset=512;

        void Awake()
        {
            buttonColliders = new[]
                { undoButton, resetButton, nextButton, turnLeftButton, turnRightButton, minusButton, plusButton };
            if (resetButton) board.PlaceStatus(resetButton.transform);
            // GalleryBuilder places the lettering beside the button as a separate scene object.
            if (nextButton)
                foreach (var label in Object.FindObjectsByType<TextMesh>(FindObjectsSortMode.None))
                    if (label.text == "NEXT" && Vector3.Distance(label.transform.position, nextButton.transform.position) < .05f)
                    {
                        levelButtonLabel = label;
                        break;
                    }
        }

        // PICO reports session focus: the board must not react while the system menu is open.
        void OnEnable() => PICOFeature.onAppFocusedAction += OnFocus;
        void OnDisable() => PICOFeature.onAppFocusedAction -= OnFocus;
        void OnFocus(bool value) => focused = value;

        // Control names shared by the PICO 4 and PICO 4 Ultra OpenXR controller profiles. Trigger and grip
        // are read as analog values: the PICO emulator reports only those, never the separate click actions.
        static bool Down(XRController hand, string control) =>
            (hand?.TryGetChildControl<AxisControl>(control)?.ReadValue() ?? 0) > .5f;

        void Update()
        {
            if (!focused) return;
            XRController r = XRController.rightHand, l = XRController.leftHand;
            var stick = r?.TryGetChildControl<Vector2Control>("thumbstick")?.ReadValue() ?? Vector2.zero;
            Point();
            int buttons = 0;
            if (Down(r, "trigger")) buttons |= Trigger;
            if (Down(r, "grip")) buttons |= Cancel;
            if (Down(r, "primaryButton")) buttons |= Next;
            if (Down(r, "secondaryButton")) buttons |= Prev;
            if (Down(l, "primaryButton")) buttons |= Undo;
            if (Down(l, "secondaryButton")) buttons |= Reset;
            if (Mathf.Abs(stick.x) > .7f) buttons |= stick.x < 0 ? Left : Right;
            else if (Mathf.Abs(stick.y) > .7f) buttons |= stick.y < 0 ? Minus : Plus;
            int pressed = buttons & ~previous;
            bool backwards = (buttons & Cancel) != 0;
            if (levelButtonLabel && ((buttons ^ previous) & Cancel) != 0)
                levelButtonLabel.text = backwards ? "PREV" : "NEXT";
            previous = buttons;
            if ((pressed & Reset) != 0) { ResetBoard(); return; }
            if ((pressed & Undo) != 0) { UndoMove(); return; }
            if ((pressed & Trigger) != 0 && hovered) { Press(hovered, backwards); return; }
            if ((pressed & Left) != 0) board.Rotate(-1);
            if ((pressed & Right) != 0) board.Rotate(1);
            if (board.Busy || board.State.Solved) return;
            if (!locked && !cycling && aimPose)
            {
                string id = board.Aim(new Ray(aimPose.position, aimPose.forward));
                if (board.Focus != id) board.Highlight(id);
            }
            if ((pressed & Cancel) != 0) CancelFocus();
            else if ((pressed & Next) != 0) NextPiece();
            else if ((pressed & Prev) != 0) PreviousPiece();
            else if ((pressed & Minus) != 0) SlideMinus();
            else if ((pressed & Plus) != 0) SlidePlus();
            else if ((pressed & Trigger) != 0) Confirm();
        }

        void Point()
        {
            if (!aimPose) return;
            bool hit = Physics.Raycast(aimPose.position, aimPose.forward, out var info, 3);
            if (beam) beam.localScale = new Vector3(1, 1, hit ? info.distance : 3);
            var target = hit && System.Array.IndexOf(buttonColliders, info.collider) >= 0 ? info.collider : null;
            if (target == hovered) return;
            if (hovered) hovered.GetComponent<Renderer>().SetPropertyBlock(null);
            if (target) CarriagePresenter.Tint(target.GetComponent<Renderer>(), Color.cyan);
            hovered = target;
        }
        void Press(Collider button, bool backwards)
        {
            if (button == undoButton) UndoMove();
            else if (button == resetButton) ResetBoard();
            else if (button == turnLeftButton) board.Rotate(-1);
            else if (button == turnRightButton) board.Rotate(1);
            else if (button == minusButton) SlideMinus();
            else if (button == plusButton) SlidePlus();
            else if (button == nextButton)
            {
                if (backwards) board.PreviousLevel();
                else board.NextLevel();
                CancelFocus();
            }
        }

        public void CancelFocus()
        {
            if (board.Busy) return;
            locked = cycling = false;
            board.Highlight(null);
        }
        void Cycle(int sign)
        {
            if (board.Busy || board.State.Solved) return;
            board.Cycle(sign);
            board.Selected();
            locked = cycling = true;
        }
        public void NextPiece() => Cycle(1);
        public void PreviousPiece() => Cycle(-1);
        public void Confirm()
        {
            if (board.Busy) return;
            if (!cycling && aimPose)
            {
                // A locked piece must not swallow clicks meant for another one, or for empty space.
                string id = board.Aim(new Ray(aimPose.position, aimPose.forward));
                if (id != board.Focus)
                {
                    board.Highlight(id);
                    locked = id != null;
                    if (locked) board.Selected();
                    return;
                }
            }
            if (board.Focus == null) return;
            if (!locked) { locked = true; board.Selected(); }
            else Act(0);
        }
        void Act(int d)
        {
            if (board.Busy || board.Focus == null) return;
            board.Execute(d);
            // Keep a rejected piece locked so the ray can move directly to a slide button.
            if (board.Busy && board.LastResult.Reason != "order") locked = cycling = false;
        }
        public void SlideMinus() => Act(-1);
        public void SlidePlus() => Act(1);
        public void UndoMove() { board.UndoMove(); CancelFocus(); }
        public void ResetBoard() { board.ResetBoard(); CancelFocus(); }
    }
}
