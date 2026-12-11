using UnityEngine;

namespace BillionCansFactory.VFX
{
    /// <summary>
    /// Tiny shared animator for ambient world motion (visual upgrade
    /// batch): spinning drums/discs/arms, the crusher press bobbing,
    /// conveyor belt stripes scrolling, clouds drifting. One component
    /// per moving part, configured once from GameplayBootstrap.
    ///
    /// No per-frame allocations: the base local position is cached at
    /// setup and Update only writes transform values. Motion is in
    /// local space so parts can be parented to their machine.
    /// </summary>
    public class AmbientAnimator : MonoBehaviour
    {
        public enum Mode
        {
            Rotate,   // spin around a local axis
            Bob,      // sine up/down around the base position
            ScrollX,  // move +X in local space, wrap inside [minX, maxX]
        }

        private Mode _mode;
        private Vector3 _axis = Vector3.up;
        private float _speed = 1f;
        private float _amplitude = 0.15f;
        private float _phase;
        private float _minX;
        private float _maxX;
        private Vector3 _basePosition;
        private bool _ready;

        /// <summary>Spin around a local axis, degrees per second.</summary>
        public void Spin(Vector3 localAxis, float degreesPerSecond)
        {
            _mode = Mode.Rotate;
            _axis = localAxis;
            _speed = degreesPerSecond;
            _ready = true;
        }

        /// <summary>Sine bob along local Y. Speed is radians per second.</summary>
        public void Bobbing(float amplitude, float radiansPerSecond, float phase = 0f)
        {
            _mode = Mode.Bob;
            _amplitude = amplitude;
            _speed = radiansPerSecond;
            _phase = phase;
            _basePosition = transform.localPosition;
            _ready = true;
        }

        /// <summary>Scroll along local +X at units/sec, wrapping in [minX, maxX].</summary>
        public void Scroll(float unitsPerSecond, float minX, float maxX)
        {
            _mode = Mode.ScrollX;
            _speed = unitsPerSecond;
            _minX = minX;
            _maxX = maxX;
            _basePosition = transform.localPosition;
            _ready = true;
        }

        private void Update()
        {
            if (!_ready) return;
            switch (_mode)
            {
                case Mode.Rotate:
                    transform.Rotate(_axis, _speed * Time.deltaTime, Space.Self);
                    break;
                case Mode.Bob:
                {
                    Vector3 p = _basePosition;
                    p.y += Mathf.Sin(Time.time * _speed + _phase) * _amplitude;
                    transform.localPosition = p;
                    break;
                }
                case Mode.ScrollX:
                {
                    Vector3 p = transform.localPosition;
                    p.x += _speed * Time.deltaTime;
                    float span = _maxX - _minX;
                    if (span > 0f)
                    {
                        while (p.x > _maxX) p.x -= span;
                        while (p.x < _minX) p.x += span;
                    }
                    p.y = _basePosition.y;
                    p.z = _basePosition.z;
                    transform.localPosition = p;
                    break;
                }
            }
        }
    }
}
