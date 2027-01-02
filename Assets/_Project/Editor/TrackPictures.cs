using System.Collections.Generic;
using System.IO;
using System.Linq;
using Unbounded.Core;
using Unbounded.Track;
using Unbounded.Vehicle;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Unbounded.Editor
{
    /// <summary>
    /// Takes the picture of each Track that the Track screen shows, in its own
    /// scene with cars on the Road. Run it again when a Track has changed:
    /// Unity -batchmode -quit -projectPath . -executeMethod Unbounded.Editor.TrackPictures.Take
    /// It needs a graphics card, so leave out -nographics.
    /// </summary>
    public static class TrackPictures
    {
        private const int Width = 1920;
        private const int Height = 1080;

        /// <summary>Where the camera stands along each Track, how far to the side, how high, and how far ahead it looks.</summary>
        private static readonly (float Distance, float Side, float Up, float Ahead)[] Places =
        {
            (250f, 1f, 4.5f, 60f),
            (250f, 1f, 4.5f, 60f),
            (250f, 1f, 4.5f, 60f),
            (250f, 1f, 4.5f, 60f),
            (250f, 1f, 4.5f, 60f)
        };

        [MenuItem("Unbounded/Take Track Pictures")]
        public static void Take()
        {
            // Otherwise what is drawn for the first time may still be a stand-in.
            ShaderUtil.allowAsyncCompilation = false;
            foreach (TrackChoice choice in TrackChoice.All)
            {
                EditorSceneManager.OpenScene("Assets/_Project/Scenes/" + choice.Scene + ".unity", OpenSceneMode.Single);
                (float distance, float side, float up, float ahead) = Places[choice.Index];
                string path = MenuBuilder.PictureOf(choice);
                File.WriteAllBytes(path, Shoot(distance, side, up, ahead).EncodeToJPG(88));
                AssetDatabase.ImportAsset(path);
                Debug.Log("Took a picture of " + choice.Name);
            }
        }

        private static Texture2D Shoot(float distance, float side, float up, float ahead)
        {
            var track = Object.FindAnyObjectByType<TrackRoot>();
            List<CarController> cars = Object.FindObjectsByType<CarController>()
                .OrderByDescending(car => car.CompareTag("Player")).ToList();
            for (int i = 0; i < cars.Count; i++)
            {
                Pose road = track.SamplePose(distance + 16f + i * 9f, i % 2 == 0 ? 2.5f : -2f);
                cars[i].transform.SetPositionAndRotation(
                    road.position + Vector3.up * (cars[i].transform.position.y - road.position.y), road.rotation);
            }

            // Moving the cars would draw a skid mark all the way from the Grid.
            foreach (TrailRenderer mark in Object.FindObjectsByType<TrailRenderer>())
            {
                mark.enabled = false;
            }

            Camera camera = Camera.main;
            Pose stand = track.SamplePose(distance, side);
            Pose target = track.SamplePose(distance + ahead, 0f);
            camera.transform.position = stand.position + Vector3.up * up;
            camera.transform.LookAt(target.position + Vector3.up * 1.5f);
            camera.fieldOfView = 50f;

            var screen = new RenderTexture(Width, Height, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB)
            {
                antiAliasing = 4
            };
            camera.targetTexture = screen;
            // The first time loads the textures, and the second is the picture.
            camera.Render();
            camera.Render();
            RenderTexture.active = screen;
            var picture = new Texture2D(Width, Height, TextureFormat.RGB24, false);
            picture.ReadPixels(new Rect(0f, 0f, Width, Height), 0, 0);
            picture.Apply();
            RenderTexture.active = null;
            camera.targetTexture = null;
            return picture;
        }
    }
}
