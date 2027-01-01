using UnityEngine;

namespace Football.Game
{
    /// <summary>Mide la dirección del gesto y la mayor desviación perpendicular al segmento de punta a punta.</summary>
    internal sealed class ShotGesture
    {
        private readonly Vector2[] _points = new Vector2[40];
        private int _count;
        private Vector2 _end;

        public Vector2 Direction => _count > 0 ? _end - _points[0] : Vector2.zero;

        public void Start(Vector2 point)
        {
            _count = 1;
            _points[0] = _end = point;
        }

        public void Clear() => _count = 0;

        public void Add(Vector2 point)
        {
            _end = point;
            if (_count == 0 || (point - _points[_count - 1]).sqrMagnitude < 36f)
                return;

            if (_count == _points.Length)
            {
                for (int i = 1; i < _count / 2; i++)
                    _points[i] = _points[i * 2];
                _count /= 2;
            }

            _points[_count++] = point;
        }

        public bool TryCurve(out int side, out float strength)
        {
            Vector2 line = Direction;
            float length = line.magnitude, bulge = 0f;
            side = 0;
            strength = 0f;
            if (length < 102f || line.y < 55f)
                return false;

            Vector2 right = new Vector2(line.y, -line.x) / length;
            for (int i = 1; i < _count; i++)
            {
                float offset = Vector2.Dot(_points[i] - _points[0], right);
                if (Mathf.Abs(offset) > Mathf.Abs(bulge))
                    bulge = offset;
            }
            if (Mathf.Abs(bulge) < 14f)
                return false;

            side = bulge > 0f ? 1 : -1;
            strength = Mathf.Lerp(0.38f, 1f, Mathf.InverseLerp(14f, 80f, Mathf.Abs(bulge)));
            return true;
        }
    }
}
