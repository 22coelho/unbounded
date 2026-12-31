using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using Unbounded.App;
using Unbounded.Track;
using Unbounded.UI;
using Unbounded.Vehicle;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace Unbounded.Tests.PlayMode
{
    /// <summary>
    /// Nitro widens the lens and lights streaks at the screen's edges, and both
    /// go away again. The streaks never reach the middle or cover the HUD.
    /// </summary>
    public sealed class SpeedRushTests
    {
        private TrackRoot _track;
        private CarController _car;
        private Rigidbody _body;
        private ChaseCameraFeedbackRig _rig;
        private SpeedStreaks _streaks;

        private IEnumerator Load()
        {
            SceneManager.LoadScene("Main");
            yield return null;
            yield return null;

            foreach (PlayerInputReader reader in Object.FindObjectsByType<PlayerInputReader>())
            {
                reader.enabled = false;
            }

            foreach (AiDriver driver in Object.FindObjectsByType<AiDriver>())
            {
                Object.Destroy(driver.gameObject);
            }

            _track = Object.FindAnyObjectByType<TrackRoot>();
            _car = Object.FindAnyObjectByType<LapProgressTracker>().GetComponent<CarController>();
            _body = _car.GetComponent<Rigidbody>();
            _rig = Object.FindAnyObjectByType<ChaseCameraFeedbackRig>();
            _streaks = Object.FindAnyObjectByType<SpeedStreaks>(FindObjectsInactive.Include);
            Assert.That(_streaks, Is.Not.Null, "The scene has no streaks.");
            yield return null;
        }

        private IEnumerator Drive(float speed, bool nitro, float seconds)
        {
            for (float time = 0f; time < seconds; time += Time.fixedDeltaTime)
            {
                Pose pose = _track.SamplePose(40f + speed * time);
                _body.position = pose.position + Vector3.up * 0.05f;
                _body.rotation = pose.rotation;
                _body.linearVelocity = pose.rotation * Vector3.forward * speed;
                _body.angularVelocity = Vector3.zero;
                _car.SetInput(new HandlingInput { Throttle = 1f, Nitro = nitro });
                yield return new WaitForFixedUpdate();
            }

            yield return null;
        }

        private bool StreaksShown => _streaks.GetComponentInParent<Canvas>(true).enabled;

        [UnityTest]
        public IEnumerator NitroRushesInAndOutAndARestartCutsIt()
        {
            yield return Load();

            yield return Drive(30f, false, 1f);
            float plain = Camera.main.fieldOfView;
            Assert.That(StreaksShown, Is.False, "Ordinary speed must leave the picture alone.");

            yield return Drive(30f, true, 1.2f);
            Assert.That(_car.IsBoosting, Is.True, "The test failed to light the Nitro.");
            Assert.That(Camera.main.fieldOfView, Is.GreaterThan(plain + 3f));
            Assert.That(StreaksShown, Is.True);
            Assert.That(_streaks.Intensity, Is.GreaterThan(0.9f));

            yield return Drive(30f, false, 2.5f);
            Assert.That(Camera.main.fieldOfView, Is.EqualTo(plain).Within(0.5f));
            Assert.That(StreaksShown, Is.False);

            _car.ResetNitro();
            yield return Drive(30f, true, 0.8f);
            Assert.That(StreaksShown, Is.True);
            _car.SetInput(default);
            Object.FindAnyObjectByType<RaceController>().RestartRace();
            yield return new WaitForFixedUpdate();
            yield return null;
            yield return null;
            Assert.That(_rig.Rush, Is.LessThan(0.1f), "A restart must not carry the rush onto the Grid.");
        }

        [UnityTest]
        public IEnumerator TheStreaksKeepToTheEdgesUnderTheHud()
        {
            yield return Load();
            Canvas canvas = _streaks.GetComponentInParent<Canvas>(true);
            Canvas hud = Object.FindAnyObjectByType<RaceHud>().GetComponent<Canvas>();
            Assert.That(canvas.sortingOrder, Is.LessThan(hud.sortingOrder), "The HUD must stay on top.");
            Assert.That(_streaks.raycastTarget, Is.False);
            _rig.enabled = false;

            var vertices = new List<UIVertex>();
            foreach (Vector2 size in new[]
                     {
                         new Vector2(1024f, 768f), new Vector2(1280f, 720f),
                         new Vector2(1920f, 1080f), new Vector2(3440f, 1440f)
                     })
            {
                for (int frame = 0; frame < 20; frame++)
                {
                    _streaks.Intensity = 1f;
                    yield return null;

                    using (var mesh = new VertexHelper())
                    {
                        _streaks.Fill(mesh, new Rect(-size * 0.5f, size));
                        vertices.Clear();
                        mesh.GetUIVertexStream(vertices);
                    }

                    Assert.That(vertices.Count, Is.GreaterThan(0));
                    foreach (UIVertex vertex in vertices)
                    {
                        Assert.That(Mathf.Abs(vertex.position.x),
                            Is.GreaterThan(size.x * 0.5f * SpeedStreaks.ClearMiddle - size.y * 0.01f),
                            "A streak crosses the Road ahead at " + size);
                        Assert.That(vertex.color.a, Is.LessThan(90), "A streak is bright enough to flash.");
                    }
                }
            }
        }
    }
}
