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
        readonly Dictionary<string, (Transform body, Transform left, Transform right)> wings =
            new Dictionary<string, (Transform, Transform, Transform)>();
        readonly Dictionary<string, List<Renderer>> surfaces = new Dictionary<string, List<Renderer>>();
        static readonly Color Brass = new Color(.83f,.53f,.18f);
        Mesh bird, leftWing, rightWing, sculpture;
        ProceduralAudio sounds;
        TextMesh status;
        float statusUntil;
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

        void Accent(Transform parent, Vector3 center, Vector3 size, Color color)
        {
            var trim = Box(parent, center*pitch, size, solid);
            Tint(trim.GetComponent<Renderer>(), color);
        }

        Transform Model(string id, Transform parent, Mesh mesh, Vector3 center, float scale)
        {
            var part = new GameObject(mesh.name).transform;
            part.SetParent(parent, false);
            part.localPosition = center*scale;
            part.localScale = Vector3.one*scale;
            part.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = part.gameObject.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = solid;
            surfaces[id].Add(renderer);
            return part;
        }

        void Exhibit(Transform root, PieceSpec piece)
        {
            bool folded = piece.Id == "Bird" || piece.Id == "Wing" || piece.Id == "Harp";
            foreach (var c in piece.Cells)
            {
                var cell = new Vector3(c.x,c.y,c.z);
                var hit = root.gameObject.AddComponent<BoxCollider>();
                hit.center = cell*pitch;
                hit.size = Vector3.one*(.91f*pitch);
                hits.Add(hit, piece.Id);

                // A tray for every occupied cell preserves the outline of L-shaped exhibits.
                var tray = Box(root, (cell + Vector3.down*.38f)*pitch, new Vector3(.91f,.15f,.91f), solid);
                surfaces[piece.Id].Add(tray.GetComponent<Renderer>());
                Accent(root, cell + Vector3.down*.32f, new Vector3(.92f,.025f,.92f), Brass);
                if (!folded) Model(piece.Id, root, sculpture, cell, pitch);
            }
            Accent(root, new Vector3(0,-.39f,-.46f), new Vector3(.40f,.085f,.018f), new Color(1,.93f,.77f));
            if (!folded) return;
            var body = Model(piece.Id, root, bird, Vector3.zero, pitch);
            float h = ProceduralExhibits.Hinge;
            var left = Model(piece.Id, body, leftWing, new Vector3(-h,-h,0), 1);
            var right = Model(piece.Id, body, rightWing, new Vector3(h,-h,0), 1);
            wings.Add(piece.Id, (body, left, right));
        }

        void Unfold(string id, float progress)
        {
            var pair = wings[id];
            float angle = ProceduralExhibits.Spread*progress;
            pair.body.localPosition = Vector3.up*(pitch*.32f*progress);
            pair.left.localRotation = Quaternion.Euler(0,0,angle);
            pair.right.localRotation = Quaternion.Euler(0,0,-angle);
        }

        void OnDestroy()
        {
            sounds?.Dispose();
            if (status) Destroy(status.gameObject);
            Destroy(bird);
            Destroy(leftWing);
            Destroy(rightWing);
            Destroy(sculpture);
        }

        void Awake()
        {
            sounds = new ProceduralAudio(gameObject);
            bird = ProceduralExhibits.Bird();
            leftWing = ProceduralExhibits.Wing(true);
            rightWing = ProceduralExhibits.Wing(false);
            sculpture = ProceduralExhibits.Sculpture();
            initial = transform.localRotation;
            Load(levelId);
        }

        internal void PlaceStatus(Transform resetButton)
        {
            if (!title || !resetButton) return;
            status = Instantiate(title, resetButton.position + Vector3.down*.09f, Quaternion.identity);
            status.name = "Plinth status";
            status.characterSize = .0046f;
            status.color = new Color(1,.74f,.35f);
            status.text = "";
        }

        void Update()
        {
            if (statusUntil > 0 && Time.unscaledTime >= statusUntil)
            {
                statusUntil = 0;
                if (status) status.text = "";
            }
        }

        internal void Selected() => sounds.Play(Cue.Select);

        public void NextLevel() => ChangeLevel(1);
        public void PreviousLevel() => ChangeLevel(-1);

        void ChangeLevel(int step)
        {
            var pack = JsonUtility.FromJson<PuzzlePack>(puzzles.text);
            int n = pack.levels.Length;
            int i = System.Array.FindIndex(pack.levels, l => l.id == levelId);
            ShowLevel(pack, (i+step+n)%n);
        }

        public void Load(string id)
        {
            var pack = JsonUtility.FromJson<PuzzlePack>(puzzles.text);
            int index = System.Array.FindIndex(pack.levels, l => l.id == id);
            if (index < 0) throw new System.ArgumentException("Unknown level " + id);
            ShowLevel(pack, index);
        }

        void ShowLevel(PuzzlePack pack, int index)
        {
            string id = pack.levels[index].id;
            var level = LevelLoader.Load(pack, id);
            StopAllCoroutines();
            foreach (Transform child in transform)
            {
                child.gameObject.SetActive(false);
                Destroy(child.gameObject);
            }
            views.Clear();
            surfaces.Clear();
            wings.Clear();
            hits.Clear();
            selectable.Clear();
            levelId = id;
            LastResult = null;
            turns = 0;
            Rotate(0);
            if (title)
            {
                string caption = id.Substring(id.IndexOf('_')+1).Replace('_',' ').ToUpperInvariant();
                title.text = $"{index+1:00} / {pack.levels.Length:00} · {caption}";
            }
            State = new GridState(level);
            foreach (var p in State.Level.Pieces)
            {
                var root = new GameObject(p.Id).transform;
                root.SetParent(transform, false);
                views.Add(p.Id, root);
                if (p.Kind != PieceKind.Frame) selectable.Add(p.Id);
                surfaces.Add(p.Id, new List<Renderer>());
                if (p.Kind == PieceKind.Exhibit)
                {
                    Exhibit(root, p);
                    continue;
                }
                foreach (var c in p.Cells)
                {
                    var block = Box(root, new Vector3(c.x,c.y,c.z)*pitch, Vector3.one*.91f, solid,
                        p.Kind == PieceKind.Frame ? null : p.Id);
                    surfaces[p.Id].Add(block.GetComponent<Renderer>());
                }
                if (p.Kind == PieceKind.Rail)
                {
                    bool x = p.Axis == RailAxis.X;
                    var dir = x ? Vector3.right : Vector3.forward;
                    float center = (p.Min+p.Max)*.5f - (x ? p.Origin.x : p.Origin.z);
                    // Keep the guide in the gap between columns, clear of the lift.
                    var edge = x ? Vector3.forward : Vector3.right;
                    var guide = Local(p.Origin)/pitch + dir*center + edge*.5f;
                    var size = Vector3.one*.028f + dir*(p.Max-p.Min+.89f);
                    Accent(transform, guide + Vector3.up*.085f, size, Brass);
                    Accent(transform, guide - Vector3.up*.085f, size, Brass);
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
                foreach (var r in surfaces[p.Id]) Tint(r, color);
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
            if (step != 0) sounds.Play(Cue.Turn);
            turns = (turns+step)%4;
            transform.localRotation = initial * Quaternion.Euler(0,90*turns,0);
        }

        public void Execute(int delta)
        {
            if (Busy || Focus == null) return;
            LastResult = delta == 0 ? State.TryLift(Focus) : State.TrySlide(Focus, delta);
            ghost.gameObject.SetActive(false);
            if (LastResult.Accepted || LastResult.FirstBlockedCell.HasValue)
            {
                if (status) status.text = "";
                StartCoroutine(Play(views[Focus], LastResult, delta));
            }
            else if (delta == 0 && LastResult.Reason == "order")
            {
                var piece = State.Level.Pieces.First(p => p.Id == Focus);
                bool railOnly = piece.Kind == PieceKind.Rail && !State.Level.Order.Contains(Focus);
                StartCoroutine(Reject(views[Focus], railOnly));
            }
        }

        IEnumerator Reject(Transform view, bool railOnly)
        {
            Busy = true;
            sounds.Play(Cue.Reject);
            if (status)
            {
                status.text = railOnly ? "RAIL ONLY · USE SLIDE - / +" :
                    "LIFT " + State.Level.Order[State.Delivered].ToUpperInvariant() + " FIRST";
                statusUntil = Time.unscaledTime + 1.6f;
            }
            foreach (var r in surfaces[Focus]) Tint(r, new Color(1,.55f,.08f));
            var rest = view.localPosition;
            var horizontal = transform.InverseTransformDirection(Vector3.right);
            for (float t = 0; t < 1; t += Time.unscaledDeltaTime/.18f)
            {
                float offset = .034f*(1-t)*(1-t)*Mathf.Sin(6*Mathf.PI*t);
                view.localPosition = rest + horizontal*(pitch*offset);
                yield return null;
            }
            view.localPosition = rest;
            Highlight(Focus);
            Busy = false;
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
            if (result.Accepted) sounds.Play(delta == 0 ? Cue.Clear : Cue.Detent);
            if (result.Accepted && delta == 0 && wings.ContainsKey(Focus))
            {
                // Start opening only once the lowest cell has cleared the top of the carriage.
                for (float t = 0; t < 1; t += Time.unscaledDeltaTime/.46f)
                {
                    Unfold(Focus, Mathf.SmoothStep(0, 1, t));
                    yield return null;
                }
                Unfold(Focus, 1);
                yield return new WaitForSecondsRealtime(.18f);
            }
            if (!result.Accepted)
            {
                sounds.Play(Cue.Blocked);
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
            if (status) status.text = "";
            ghost.gameObject.SetActive(false);
            foreach (var id in wings.Keys) Unfold(id, 0);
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
