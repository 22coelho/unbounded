using Unbounded.Core;
using Unbounded.Vehicle;
using UnityEngine;

namespace Unbounded.App
{
    /// <summary>
    /// Shows the player's <see cref="CarChoice"/>. The car carries every body,
    /// each with its own wheels, and only the chosen one is active. The colour
    /// goes on the slots that hold the car's paint, through one copy of it, so
    /// glass and trim keep theirs and the shared asset is never written to.
    /// </summary>
    public sealed class PlayerCarLook : MonoBehaviour
    {
        private static readonly int BaseColor = Shader.PropertyToID("_BaseColor");

        [SerializeField] private WheelVisuals[] _bodies = new WheelVisuals[0];
        [SerializeField] private Material _paint;
        [SerializeField] private GrassEffects _grass;

        private Material _ownPaint;

        /// <summary>The choice on show.</summary>
        public CarChoice Choice { get; private set; }

        /// <summary>The bodies in the order of <see cref="CarChoice.Bodies"/>, for tests.</summary>
        public WheelVisuals[] Bodies => _bodies;

        /// <summary>Wires the look when the scene is built from the editor.</summary>
        public void Configure(WheelVisuals[] bodies, Material paint, GrassEffects grass)
        {
            _bodies = bodies;
            _paint = paint;
            _grass = grass;
        }

        public void Show(CarChoice choice)
        {
            Choice = choice;
            for (int i = 0; i < _bodies.Length; i++)
            {
                _bodies[i].gameObject.SetActive(i == choice.Body);
            }

            if (_grass != null && choice.Body < _bodies.Length)
            {
                _grass.SetWheels(_bodies[choice.Body].Wheels);
            }

            if (_paint != null)
            {
                OwnPaint().SetColor(BaseColor, choice.Color.linear);
            }
        }

        private Material OwnPaint()
        {
            if (_ownPaint != null)
            {
                return _ownPaint;
            }

            _ownPaint = new Material(_paint) { name = _paint.name };
            foreach (WheelVisuals body in _bodies)
            {
                foreach (MeshRenderer part in body.GetComponentsInChildren<MeshRenderer>(true))
                {
                    Material[] slots = part.sharedMaterials;
                    bool painted = false;
                    for (int i = 0; i < slots.Length; i++)
                    {
                        if (slots[i] == _paint)
                        {
                            slots[i] = _ownPaint;
                            painted = true;
                        }
                    }

                    if (painted)
                    {
                        part.sharedMaterials = slots;
                    }
                }
            }

            return _ownPaint;
        }

        private void OnDestroy()
        {
            if (_ownPaint != null)
            {
                Destroy(_ownPaint);
            }
        }
    }
}
