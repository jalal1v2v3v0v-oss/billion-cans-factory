using System.Collections.Generic;
using UnityEngine;

namespace BillionCansFactory.Cans
{
    /// <summary>
    /// Object pool for CanView bodies (guide sections 9, 19). The pile
    /// shows only a few dozen near cans; the billion is a logical count.
    /// No Instantiate/Destroy during play — views are reused. If the pool
    /// is exhausted, Get returns null and the caller simply shows fewer
    /// cans; gameplay never depends on a view existing.
    /// </summary>
    public class CanPool
    {
        private const int DefaultMaxActive = 48;

        private readonly Stack<CanView> _free = new Stack<CanView>();
        private readonly HashSet<CanView> _active = new HashSet<CanView>();
        private readonly Transform _parent;
        private readonly int _maxActive;

        public CanPool(Transform parent, int maxActive = DefaultMaxActive)
        {
            _parent = parent;
            _maxActive = Mathf.Max(1, maxActive);
        }

        public int ActiveCount => _active.Count;

        public CanView Get(Vector3 position, Quaternion rotation)
        {
            if (_active.Count >= _maxActive) return null;
            CanView view;
            if (_free.Count > 0)
            {
                view = _free.Pop();
                view.transform.SetPositionAndRotation(position, rotation);
            }
            else
            {
                var go = new GameObject("CanView");
                go.transform.SetParent(_parent, false);
                go.transform.SetPositionAndRotation(position, rotation);
                view = go.AddComponent<CanView>();
            }
            view.gameObject.SetActive(true);
            _active.Add(view);
            return view;
        }

        public void Release(CanView view)
        {
            if (view == null || !_active.Remove(view)) return;
            view.gameObject.SetActive(false);
            _free.Push(view);
        }

        public void ReleaseAll()
        {
            foreach (var view in new List<CanView>(_active))
                Release(view);
        }
    }
}
