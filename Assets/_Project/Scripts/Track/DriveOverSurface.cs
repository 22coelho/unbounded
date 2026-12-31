using Unity.Collections;
using UnityEngine;

namespace Unbounded.Track
{
    /// <summary>
    /// Lets the Road and the Kerbs carry a car but never block it. Physics tests
    /// a car's box against each triangle on its own, so where the box runs into a
    /// triangle's edge, at a Kerb's lip or at a join in the mesh, it can report a
    /// wall and stop the car dead. Reshaping the mesh only moves that edge, so
    /// this drops the sideways contacts and keeps the ones that carry the car.
    /// </summary>
    [RequireComponent(typeof(Collider))]
    public sealed class DriveOverSurface : MonoBehaviour
    {
        /// <summary>A contact normal pointing up less than this blocks the car rather than carrying it.</summary>
        private const float CarryingNormal = 0.7f;

        /// <summary>A gap, in metres, that no car can close in one physics step.</summary>
        private const float OutOfReach = 100f;

        private EntityId _collider;

        private void OnEnable()
        {
            var surface = GetComponent<Collider>();
            _collider = surface.GetEntityId();
            surface.hasModifiableContacts = true;
            Physics.ContactModifyEvent += DropSidewaysContacts;
            Physics.ContactModifyEventCCD += DropSidewaysContacts;
        }

        private void OnDisable()
        {
            Physics.ContactModifyEvent -= DropSidewaysContacts;
            Physics.ContactModifyEventCCD -= DropSidewaysContacts;
        }

        /// <summary>Runs on the physics threads, so it may touch nothing but the contacts.</summary>
        private void DropSidewaysContacts(PhysicsScene scene, NativeArray<ModifiableContactPair> pairs)
        {
            foreach (ModifiableContactPair pair in pairs)
            {
                if (pair.colliderEntityId != _collider && pair.otherColliderEntityId != _collider)
                {
                    continue;
                }

                for (int i = 0; i < pair.contactCount; i++)
                {
                    if (Mathf.Abs(pair.GetNormal(i).y) < CarryingNormal)
                    {
                        // Not IgnoreContact: a contact it ignores can still stop
                        // the car when the same pair also holds carrying ones.
                        pair.SetSeparation(i, OutOfReach);
                    }
                }
            }
        }
    }
}
