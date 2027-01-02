using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace Unbounded.Editor
{
    /// <summary>
    /// The car bodies. The scripts in <c>Tools/cars</c> model them, and name each
    /// material after what it covers. Spawning swaps those names for the scene's
    /// own materials and gives every corner the one wheel a model carries.
    /// </summary>
    internal static class CarModels
    {
        internal sealed class CarBody
        {
            public readonly string Name;

            /// <summary>How long the car is drawn, in metres. Its collider is 4 m for every body.</summary>
            public readonly float Length;

            public string AssetPath => Path.Combine(CarFolder, Name + ".fbx");

            public CarBody(string name, float length)
            {
                Name = name;
                Length = length;
            }
        }

        private const string CarFolder = "Assets/_Project/Art/Cars";

        /// <summary>
        /// Every body, in the order of <see cref="Core.CarChoice.Bodies"/>. The lengths
        /// keep each car inside the car screen in every window shape.
        /// </summary>
        public static readonly CarBody[] All =
        {
            new CarBody("Velarca", 3.5f),
            new CarBody("Kamuro", 3.5f),
            new CarBody("Kronwald", 3.5f),
            new CarBody("Neuner", 3.4f),
            new CarBody("Stallard", 3.55f),
            new CarBody("Picco", 2.95f),
            new CarBody("Burdock", 3.25f),
            new CarBody("Orvanne", 3.5f),
            new CarBody("Ashcombe", 3.5f),
            new CarBody("Isvind", 3.5f)
        };

        /// <summary>A model's four wheel anchors: front-left, front-right, rear-left, rear-right.</summary>
        internal static readonly string[] WheelDummies =
        {
            "wheel_lf_dummy", "wheel_rf_dummy", "wheel_lb_dummy", "wheel_rb_dummy"
        };

        /// <summary>The one anchor a model has a wheel under.</summary>
        private const string WheelSourceDummy = "wheel_rf_dummy";

        /// <summary>Adds a body under a parent, facing its +Z, in the materials named by the model.</summary>
        public static GameObject Spawn(
            CarBody body,
            Transform parent,
            IReadOnlyDictionary<string, Material> materials)
        {
            var asset = AssetDatabase.LoadAssetAtPath<GameObject>(body.AssetPath);
            if (asset == null)
            {
                throw new IOException("Missing car at " + body.AssetPath);
            }

            GameObject instance = UnityEngine.Object.Instantiate(asset, parent, false);
            instance.name = "Visual";
            instance.transform.localPosition = Vector3.zero;
            instance.transform.localScale = Vector3.one;

            // The models have their nose down -Z, while a car drives along +Z.
            instance.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);

            foreach (MeshRenderer renderer in instance.GetComponentsInChildren<MeshRenderer>(true))
            {
                Material[] slots = renderer.sharedMaterials;
                for (int i = 0; i < slots.Length; i++)
                {
                    string name = slots[i] != null ? slots[i].name : "nothing";
                    if (!materials.TryGetValue(name, out slots[i]))
                    {
                        throw new IOException(
                            "The " + body.Name + " part '" + renderer.name + "' uses '" + name +
                            "', which is not a car material.");
                    }
                }

                renderer.sharedMaterials = slots;
            }

            CompleteWheels(instance, body);
            return instance;
        }

        /// <summary>
        /// Copies the right-front wheel onto the other anchors. The left pair is not
        /// mirrored here: the scene builder mounts each wheel on a car-space pivot,
        /// where mirroring is unambiguous.
        /// </summary>
        private static void CompleteWheels(GameObject instance, CarBody body)
        {
            Transform source = FindWheelDummy(instance.transform, WheelSourceDummy, body.Name);
            if (source.GetComponentsInChildren<MeshRenderer>(true).Length == 0)
            {
                throw new IOException("The " + body.Name + " has no wheel under " + WheelSourceDummy + ".");
            }

            foreach (string name in WheelDummies)
            {
                if (name == WheelSourceDummy)
                {
                    continue;
                }

                Transform dummy = FindWheelDummy(instance.transform, name, body.Name);
                foreach (Transform child in source)
                {
                    GameObject clone = UnityEngine.Object.Instantiate(child.gameObject, dummy, false);
                    clone.name = child.name;
                }
            }
        }

        /// <summary>Finds a named anchor inside a car, or fails the build rather than leaving a wheel-less car.</summary>
        internal static Transform FindWheelDummy(Transform visual, string name, string carName)
        {
            foreach (Transform child in visual.GetComponentsInChildren<Transform>(true))
            {
                if (string.Equals(child.name, name, StringComparison.Ordinal))
                {
                    return child;
                }
            }

            throw new IOException("The " + carName + " has no " + name + ".");
        }
    }
}
