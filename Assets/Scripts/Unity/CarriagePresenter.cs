using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace LastCrate
{
    public sealed class CarriagePresenter : MonoBehaviour
    {
        public TextAsset puzzles;
        public string levelId = "L01_hidden_beam";
        public float pitch = .15f;
        public Material solid, stripedGhost;
        public TextMesh title;
        public GridState State { get; private set; }
        public bool Busy { get; private set; }
        public MoveResult LastResult { get; private set; }
        public string Focus { get; private set; }
        readonly Dictionary<string, Transform> views = new Dictionary<string, Transform>();
        readonly Dictionary<Collider, string> hits = new Dictionary<Collider, string>();
        readonly List<string> selectable = new List<string>();
        Transform ghost;
        Quaternion initial;
        int turns;

        Vector3 Local(Vec3Int a) => new Vector3(a.x-1, a.y-1, a.z-1)*pitch;

        Transform Box(Transform parent, Vector3 position, Vector3 size, Material material, string id = null)
        {
            var box = GameObject.CreatePrimitive(PrimitiveType.Cube);
            box.transform.SetParent(parent, false);
            box.transform.localPosition = position;
            box.transform.localScale = size*pitch;
            box.GetComponent<Renderer>().sharedMaterial = material;
            var col = box.GetComponent<Collider>();
            if (id == null) col.enabled = false;
            else hits.Add(col, id);
            return box.transform;
        }

        void Awake()
        {
            initial = transform.localRotation;
            Load(levelId);
        }

        public void NextLevel()
        {
            var levels = JsonUtility.FromJson<PuzzlePack>(puzzles.text).levels;
            int i = System.Array.FindIndex(levels, l => l.id == levelId);
            Load(levels[(i+1)%levels.Length].id);
        }

        public void Load(string id)
        {
            StopAllCoroutines();
            foreach (Transform child in transform)
            {
                child.gameObject.SetActive(false);
                Destroy(child.gameObject);
            }
            views.Clear();
            hits.Clear();
            selectable.Clear();
            levelId = id;
            LastResult = null;
            turns = 0;
            Rotate(0);
            if (title) title.text = id.Substring(id.IndexOf('_')+1).Replace('_',' ').ToUpperInvariant();
            State = new GridState(LevelLoader.Load(puzzles.text, levelId, JsonUtility.FromJson<PuzzlePack>));
            foreach (var p in State.Level.Pieces)
            {
                var root = new GameObject(p.Id).transform;
                root.SetParent(transform, false);
                views.Add(p.Id, root);
                if (p.Kind != PieceKind.Frame) selectable.Add(p.Id);
                foreach (var c in p.Cells)
                    Box(root, new Vector3(c.x,c.y,c.z)*pitch, Vector3.one*.91f, solid,
                        p.Kind == PieceKind.Frame ? null : p.Id);
                if (p.Kind == PieceKind.Rail)
                {
                    bool x = p.Axis == RailAxis.X;
                    var dir = x ? Vector3.right : Vector3.forward;
                    float center = (p.Min+p.Max)*.5f - (x ? p.Origin.x : p.Origin.z);
                    // Keep the guide in the gap between columns, clear of the lift.
                    var edge = x ? Vector3.forward : Vector3.right;
                    var rail = Box(transform, Local(p.Origin)+(dir*center+edge*.5f)*pitch,
                        Vector3.one*.035f + dir*(p.Max-p.Min+.89f), solid);
                    Tint(rail.GetComponent<Renderer>(), new Color(.83f,.53f,.18f));
                }
            }
            ghost = Box(transform, Vector3.zero, new Vector3(1,.018f,1), stripedGhost);
            Sync();
        }

        internal static void Tint(Renderer renderer, Color color)
        {
            var props = new MaterialPropertyBlock();
            props.SetColor("_BaseColor", color);
            props.SetColor("_Color", color);
            renderer.SetPropertyBlock(props);
        }

        public void Highlight(string id)
        {
            Focus = id;
            foreach (var p in State.Level.Pieces)
            {
                Color color = p.Id == id ? Color.cyan :
                    !State.Solved && State.Level.Order[State.Delivered] == p.Id ? new Color(1,.9f,.68f) :
                    p.Kind == PieceKind.Frame ? new Color(.21f,.24f,.27f) : new Color(.72f,.38f,.14f);
                foreach (var r in views[p.Id].GetComponentsInChildren<Renderer>()) Tint(r, color);
            }
        }

        public string Aim(Ray ray)
        {
            float best = float.PositiveInfinity;
            string id = null;
            foreach (var pair in hits)
                if (pair.Key.gameObject.activeInHierarchy && pair.Key.Raycast(ray, out var h, best)
                    && h.distance < best)
                { id = pair.Value; best = h.distance; }
            return id;
        }

        public void Cycle(int sign)
        {
            if (Busy || State.Solved || (sign != 1 && sign != -1)) return;
            int n = selectable.Count, i = selectable.IndexOf(Focus);
            if (i < 0 && sign < 0) i = 0;
            do { i = (i + sign + n) % n; } while (!State.Position(selectable[i]).HasValue);
            Highlight(selectable[i]);
        }

        public void Rotate(int step)
        {
            turns = (turns+step)%4;
            transform.localRotation = initial * Quaternion.Euler(0,90*turns,0);
        }

        public void Execute(int delta)
        {
            if (Busy || Focus == null) return;
            LastResult = delta == 0 ? State.TryLift(Focus) : State.TrySlide(Focus, delta);
            ghost.gameObject.SetActive(false);
            if (LastResult.Accepted || LastResult.FirstBlockedCell.HasValue)
                StartCoroutine(Play(views[Focus], LastResult, delta));
        }

        IEnumerator Play(Transform view, MoveResult result, int delta)
        {
            Busy = true;
            var from = view.localPosition;
            var to = Local(result.FurthestReachableCell.Value);
            for (float t = 0; t < 1; t += Time.unscaledDeltaTime*4)
            {
                view.localPosition = Vector3.Lerp(from,to,Mathf.SmoothStep(0,1,t));
                yield return null;
            }
            view.localPosition = to;
            if (!result.Accepted)
            {
                var dir = delta == 0 ? Vector3.up :
                    (State.Level.Pieces.First(p => p.Id == Focus).Axis == RailAxis.X ?
                     Vector3.right : Vector3.forward)*delta;
                ghost.localPosition = Local(result.FirstBlockedCell.Value)-dir*pitch*.5f;
                ghost.localRotation = Quaternion.FromToRotation(Vector3.up,dir);
                ghost.gameObject.SetActive(true);
                yield return new WaitForSecondsRealtime(.65f);
            }
            Sync();
        }

        void Sync()
        {
            Busy = false;
            ghost.gameObject.SetActive(false);
            foreach (var pair in views)
            {
                var a = State.Position(pair.Key);
                pair.Value.gameObject.SetActive(a.HasValue);
                if (a.HasValue) pair.Value.localPosition = Local(a.Value);
            }
            Highlight(null);
        }

        public void UndoMove() { StopAllCoroutines(); State.Undo(); LastResult = null; Sync(); }
        public void ResetBoard()
        {
            StopAllCoroutines();
            State.Reset();
            turns = 0;
            Rotate(0);
            LastResult = null;
            Sync();
        }
    }
}
