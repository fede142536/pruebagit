// Objetos, componentes y jerarquía de la escena para la versión web.
using System;
using System.Collections.Generic;

namespace UnityEngine
{
    /// <summary>Base de todo lo que maneja el motor: un objeto destruido se compara igual a null, como en Unity.</summary>
    public class Object
    {
        private static int s_ids;
        private readonly int _id = ++s_ids;
        internal bool Destroyed;
        public virtual string name { get; set; } = string.Empty;
        public HideFlags hideFlags { get; set; }

        /// <summary>Libera lo que el objeto tenga en el navegador.</summary>
        internal virtual void Release() { Destroyed = true; }

        public static void Destroy(Object o) { if (o != null) o.Release(); }
        public static void Destroy(Object o, float delay) => Destroy(o);
        public static void DestroyImmediate(Object o) => Destroy(o);
        public static void DontDestroyOnLoad(Object o) { }
        public static T[] FindObjectsByType<T>(FindObjectsSortMode mode) where T : Object => Array.Empty<T>();
        public static implicit operator bool(Object o) => !(o == null);
        public static bool operator ==(Object a, Object b)
        {
            bool na = a is null || a.Destroyed, nb = b is null || b.Destroyed;
            return na || nb ? na && nb : ReferenceEquals(a, b);
        }

        public static bool operator !=(Object a, Object b) => !(a == b);
        public override bool Equals(object o) => ReferenceEquals(this, o);
        public override int GetHashCode() => _id;
    }

    public enum FindObjectsSortMode { None }
    [Flags] public enum HideFlags { None = 0, HideAndDontSave = 61, DontSave = 52 }

    /// <summary>Pieza de un objeto de la escena.</summary>
    public class Component : Object
    {
        public GameObject gameObject { get; internal set; }
        public Transform transform => gameObject.transform;
        public override string name { get => gameObject.name; set => gameObject.name = value; }
        public string tag { get => gameObject.tag; set => gameObject.tag = value; }
        public T GetComponent<T>() where T : class => gameObject.GetComponent<T>();
        public T GetComponentInChildren<T>() where T : class => gameObject.GetComponentInChildren<T>();
        public T[] GetComponentsInChildren<T>(bool inactive = false) where T : class => gameObject.GetComponentsInChildren<T>(inactive);
        internal virtual void Attached() { }
    }

    /// <summary>Componente que se puede encender y apagar.</summary>
    public class Behaviour : Component
    {
        public bool enabled { get; set; } = true;
        public bool isActiveAndEnabled => enabled && gameObject.activeInHierarchy;
    }

    /// <summary>Componente con código del juego. La página llama a sus métodos desde <c>WebHost</c> (no hay reflexión).</summary>
    public class MonoBehaviour : Behaviour { internal override void Attached() => Football.Web.WebHost.Register(this); }

    /// <summary>Objeto de la escena.</summary>
    public sealed class GameObject : Object
    {
        private readonly List<Component> _components = new List<Component>();
        private bool _active = true, _cachedActive;
        private int _cachedAt = -1;
        internal static int ActiveVersion;

        public GameObject() : this("GameObject") { }

        public GameObject(string name, params Type[] components)
        {
            this.name = name;
            transform = Array.IndexOf(components, typeof(RectTransform)) >= 0 ? new RectTransform() : new Transform();
            transform.gameObject = this;
            foreach (Type t in components)
            {
                if (t != typeof(RectTransform)) Add((Component)Activator.CreateInstance(t));
            }
        }

        public Transform transform { get; private set; }
        public string tag { get; set; } = "Untagged";
        public int layer { get; set; }
        public bool activeSelf => _active;

        public bool activeInHierarchy
        {
            get
            {
                if (_cachedAt != ActiveVersion)
                {
                    _cachedAt = ActiveVersion;
                    Transform p = transform.parent;
                    _cachedActive = _active && !Destroyed && (p is null || p.gameObject.activeInHierarchy);
                }

                return _cachedActive;
            }
        }

        public void SetActive(bool value)
        {
            if (_active == value) return;
            _active = value;
            ActiveVersion++;
        }

        private Component Add(Component c)
        {
            if (c is UI.Graphic || c is Canvas || c is RectTransform) EnsureRect(c as RectTransform);
            if (c is RectTransform) return transform;
            c.gameObject = this;
            _components.Add(c);
            c.Attached();
            return c;
        }

        private void EnsureRect(RectTransform fresh)
        {
            if (transform is RectTransform) return;
            Transform old = transform;
            RectTransform rect = fresh ?? new RectTransform();
            rect.gameObject = this;
            rect.Replace(old);
            transform = rect;
        }

        public T AddComponent<T>() where T : Component, new() => (T)Add(new T());

        public T GetComponent<T>() where T : class
        {
            if (transform is T t) return t;
            for (int i = 0; i < _components.Count; i++)
            {
                if (_components[i] is T c && !_components[i].Destroyed) return c;
            }

            return null;
        }

        public T GetComponentInChildren<T>() where T : class
        {
            T own = GetComponent<T>();
            if (own != null) return own;
            for (int i = 0; i < transform.childCount; i++)
            {
                T k = transform.GetChild(i).gameObject.GetComponentInChildren<T>();
                if (k != null) return k;
            }

            return null;
        }

        public T[] GetComponentsInChildren<T>(bool inactive = false) where T : class
        {
            var list = new List<T>();
            Collect(list, inactive);
            return list.ToArray();
        }

        private void Collect<T>(List<T> into, bool inactive) where T : class
        {
            if (!inactive && !_active) return;
            if (transform is T t) into.Add(t);
            foreach (Component c in _components) if (c is T k && !c.Destroyed) into.Add(k);
            for (int i = 0; i < transform.childCount; i++) transform.GetChild(i).gameObject.Collect(into, inactive);
        }

        internal List<Component> Components => _components;

        internal override void Release()
        {
            if (Destroyed) return;
            Destroyed = true;
            ActiveVersion++;
            for (int i = transform.childCount - 1; i >= 0; i--) transform.GetChild(i).gameObject.Release();
            transform.SetParent(null, false);
            foreach (Component c in _components) if (!c.Destroyed) c.Release();
            transform.Release();
        }
    }

    /// <summary>Posición, rotación y tamaño dentro de la jerarquía. La matriz de mundo se calcula solo cuando hace falta.</summary>
    public class Transform : Component, System.Collections.IEnumerable
    {
        private readonly List<Transform> _children = new List<Transform>();
        private Transform _parent;
        private Vector3 _position, _scale = Vector3.one;
        private Quaternion _rotation = Quaternion.identity;
        private Matrix4x4 _world;
        private bool _dirty = true;

        public Transform parent { get => _parent; set => SetParent(value, true); }
        public int childCount => _children.Count;
        public Transform GetChild(int i) => _children[i];
        public System.Collections.IEnumerator GetEnumerator() => _children.GetEnumerator();
        public Transform root => _parent is null ? this : _parent.root;

        public Vector3 localPosition { get => _position; set { _position = value; Touch(); } }
        public Quaternion localRotation { get => _rotation; set { _rotation = value; Touch(); } }
        public Vector3 localScale { get => _scale; set { _scale = value; Touch(); } }
        public Vector3 localEulerAngles { get => _rotation.eulerAngles; set => localRotation = Quaternion.Euler(value); }
        public Vector3 eulerAngles { get => rotation.eulerAngles; set => rotation = Quaternion.Euler(value); }

        internal void Touch()
        {
            if (_dirty) return; // si ya estaba sucio, sus hijos también
            _dirty = true;
            for (int i = 0; i < _children.Count; i++) _children[i].Touch();
        }

        /// <summary>Matriz local a mundo, por referencia para no copiarla.</summary>
        internal ref readonly Matrix4x4 World
        {
            get
            {
                if (_dirty)
                {
                    Matrix4x4 local = Matrix4x4.TRS(_position, _rotation, _scale);
                    if (_parent is null) _world = local;
                    else Matrix4x4.Affine(_parent.World, local, out _world);
                    _dirty = false;
                }

                return ref _world;
            }
        }

        public Matrix4x4 localToWorldMatrix => World;
        public Matrix4x4 worldToLocalMatrix => World.inverse;

        public Vector3 position
        {
            get { ref readonly Matrix4x4 m = ref World; return new Vector3(m.m03, m.m13, m.m23); }
            set => localPosition = _parent is null ? value : _parent.InverseTransformPoint(value);
        }

        public Quaternion rotation
        {
            get => _parent is null ? _rotation : _parent.rotation * _rotation;
            set => localRotation = _parent is null ? value : Quaternion.Inverse(_parent.rotation) * value;
        }

        public Vector3 lossyScale
        {
            get
            {
                ref readonly Matrix4x4 m = ref World;
                return new Vector3(new Vector3(m.m00, m.m10, m.m20).magnitude, new Vector3(m.m01, m.m11, m.m21).magnitude, new Vector3(m.m02, m.m12, m.m22).magnitude);
            }
        }

        public Vector3 forward { get => rotation * Vector3.forward; set => rotation = Quaternion.LookRotation(value); }
        public Vector3 up => rotation * Vector3.up;
        public Vector3 right => rotation * Vector3.right;
        public Vector3 TransformPoint(Vector3 p) => World.MultiplyPoint3x4(p);
        public Vector3 TransformDirection(Vector3 p) => rotation * p;
        public Vector3 InverseTransformPoint(Vector3 p) => World.inverse.MultiplyPoint3x4(p);
        public Vector3 InverseTransformDirection(Vector3 p) => Quaternion.Inverse(rotation) * p;
        public void LookAt(Vector3 target) => LookAt(target, Vector3.up);
        public void LookAt(Vector3 target, Vector3 up) => rotation = Quaternion.LookRotation(target - position, up);
        public void LookAt(Transform target) => LookAt(target.position);
        public void SetPositionAndRotation(Vector3 p, Quaternion q) { position = p; rotation = q; }
        public void SetLocalPositionAndRotation(Vector3 p, Quaternion q) { _position = p; localRotation = q; }
        public void Rotate(float x, float y, float z) => localRotation = _rotation * Quaternion.Euler(x, y, z);
        public void Translate(Vector3 v) => localPosition = _position + _rotation * v;

        public void SetParent(Transform p, bool worldPositionStays = true)
        {
            if (ReferenceEquals(_parent, p)) return;
            Vector3 at = default;
            Quaternion facing = default;
            if (worldPositionStays && !(this is RectTransform)) { at = position; facing = rotation; }
            _parent?._children.Remove(this);
            _parent = p;
            p?._children.Add(this);
            GameObject.ActiveVersion++;
            _dirty = false;
            Touch();
            if (worldPositionStays && !(this is RectTransform)) { position = at; rotation = facing; }
        }

        public void SetAsLastSibling() => SetSiblingIndex(int.MaxValue);
        public void SetAsFirstSibling() => SetSiblingIndex(0);
        public int GetSiblingIndex() => _parent is null ? 0 : _parent._children.IndexOf(this);

        public void SetSiblingIndex(int index)
        {
            if (_parent is null) return;
            List<Transform> list = _parent._children;
            int now = list.IndexOf(this);
            index = Mathf.Clamp(index, 0, list.Count - 1);
            if (now == index) return;
            list.RemoveAt(now);
            list.Insert(index, this);
        }

        public Transform Find(string path)
        {
            int slash = path.IndexOf('/');
            string head = slash < 0 ? path : path.Substring(0, slash);
            for (int i = 0; i < _children.Count; i++)
            {
                if (_children[i].gameObject.name == head) return slash < 0 ? _children[i] : _children[i].Find(path.Substring(slash + 1));
            }

            return null;
        }

        /// <summary>Ocupa el lugar de otro Transform (al agregar interfaz a un objeto común).</summary>
        internal void Replace(Transform old)
        {
            _parent = old._parent;
            if (_parent != null) _parent._children[_parent._children.IndexOf(old)] = this;
            foreach (Transform k in old._children) { k._parent = this; _children.Add(k); }
            old._children.Clear();
            old._parent = null;
            _position = old._position; _rotation = old._rotation; _scale = old._scale;
        }
    }

    /// <summary>Rectángulo de la interfaz: anclas, pivote, posición y tamaño.</summary>
    public sealed class RectTransform : Transform
    {
        private Vector2 _anchorMin = new Vector2(0.5f, 0.5f), _anchorMax = new Vector2(0.5f, 0.5f), _pivot = new Vector2(0.5f, 0.5f), _anchored, _size = new Vector2(100f, 100f);
        internal static int LayoutVersion;
        private int _rectAt = -1;
        private Vector2 _rectSize;
        internal Canvas OwnCanvas;

        public Vector2 anchorMin { get => _anchorMin; set { _anchorMin = value; LayoutVersion++; } }
        public Vector2 anchorMax { get => _anchorMax; set { _anchorMax = value; LayoutVersion++; } }
        public Vector2 pivot { get => _pivot; set { _pivot = value; LayoutVersion++; } }
        public Vector2 anchoredPosition { get => _anchored; set { _anchored = value; } }
        public Vector2 sizeDelta { get => _size; set { if (_size.Equals(value)) return; _size = value; LayoutVersion++; } }
        public Vector2 offsetMin
        {
            get => _anchored - _size * _pivot;
            set { Vector2 o = value - offsetMin; sizeDelta = _size - o; _anchored += o * (Vector2.one - _pivot); }
        }

        public Vector2 offsetMax
        {
            get => _anchored + _size * (Vector2.one - _pivot);
            set { Vector2 o = value - offsetMax; sizeDelta = _size + o; _anchored += o * _pivot; }
        }

        internal Vector2 Size
        {
            get
            {
                if (_rectAt != LayoutVersion)
                {
                    _rectAt = LayoutVersion;
                    if (!(OwnCanvas is null) && !(parent is RectTransform)) _rectSize = OwnCanvas.Size;
                    else
                    {
                        Vector2 p = parent is RectTransform r ? r.Size : Vector2.zero;
                        _rectSize = new Vector2(_size.x + (_anchorMax.x - _anchorMin.x) * p.x, _size.y + (_anchorMax.y - _anchorMin.y) * p.y);
                    }
                }

                return _rectSize;
            }
        }

        public Rect rect { get { Vector2 s = Size; return new Rect(-s.x * _pivot.x, -s.y * _pivot.y, s.x, s.y); } }

        /// <summary>Dónde queda el pivote en el espacio local del padre.</summary>
        internal Vector2 PivotInParent
        {
            get
            {
                if (!(parent is RectTransform p)) return Vector2.zero;
                Vector2 ps = p.Size, pp = p._pivot;
                return new Vector2((_anchorMin.x + (_anchorMax.x - _anchorMin.x) * _pivot.x - pp.x) * ps.x + _anchored.x,
                    (_anchorMin.y + (_anchorMax.y - _anchorMin.y) * _pivot.y - pp.y) * ps.y + _anchored.y);
            }
        }
    }
}
