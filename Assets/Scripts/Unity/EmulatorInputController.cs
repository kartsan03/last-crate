using UnityEngine;
using UnityEngine.XR;

namespace LastCrate
{
    public sealed class EmulatorInputController : MonoBehaviour
    {
        public CarriagePresenter board;
        public Transform aimPose;
        bool locked, cycling;
        int previous;
        const int Trigger=1, Cancel=2, Next=4, Prev=8, Left=16, Right=32,
                  Minus=64, Plus=128, Undo=256, Reset=512;

        static bool Down(InputDevice device, InputFeatureUsage<bool> key) =>
            device.TryGetFeatureValue(key, out bool value) && value;

        void Update()
        {
            var r = InputDevices.GetDeviceAtXRNode(XRNode.RightHand);
            var l = InputDevices.GetDeviceAtXRNode(XRNode.LeftHand);
            r.TryGetFeatureValue(CommonUsages.primary2DAxis, out Vector2 stick);
            int buttons = 0;
            if (Down(r, CommonUsages.triggerButton)) buttons |= Trigger;
            if (Down(r, CommonUsages.gripButton)) buttons |= Cancel;
            if (Down(r, CommonUsages.primaryButton)) buttons |= Next;
            if (Down(r, CommonUsages.secondaryButton)) buttons |= Prev;
            if (Down(l, CommonUsages.primaryButton)) buttons |= Undo;
            if (Down(l, CommonUsages.secondaryButton)) buttons |= Reset;
            if (Mathf.Abs(stick.x) > .7f) buttons |= stick.x < 0 ? Left : Right;
            else if (Mathf.Abs(stick.y) > .7f) buttons |= stick.y < 0 ? Minus : Plus;
            int pressed = buttons & ~previous;
            previous = buttons;
            if ((pressed & Reset) != 0) { ResetBoard(); return; }
            if ((pressed & Undo) != 0) { UndoMove(); return; }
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
            locked = cycling = true;
        }
        public void NextPiece() => Cycle(1);
        public void PreviousPiece() => Cycle(-1);
        public void Confirm()
        {
            if (board.Busy || board.Focus == null) return;
            if (!locked) locked = true;
            else Act(0);
        }
        void Act(int d)
        {
            if (board.Busy || board.Focus == null) return;
            board.Execute(d);
            if (board.Busy) locked = cycling = false;
        }
        public void SlideMinus() => Act(-1);
        public void SlidePlus() => Act(1);
        public void UndoMove() { board.UndoMove(); CancelFocus(); }
        public void ResetBoard() { board.ResetBoard(); CancelFocus(); }
    }
}
