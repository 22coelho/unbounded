using System.Collections;
using NUnit.Framework;
using Unbounded.App;
using Unbounded.Track;
using Unbounded.UI;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Unbounded.Tests.PlayMode
{
    /// <summary>The wrong-way warning follows where the car travels, in the real Main scene.</summary>
    public sealed class WrongWayWarningTests
    {
        private TrackRoot _track;
        private Rigidbody _body;
        private GameObject _warning;
        private float _distance;
        private int _warnedSteps;

        private IEnumerator Load()
        {
            SceneManager.LoadScene("Main");
            yield return null;
            yield return null;

            foreach (AiDriver driver in Object.FindObjectsByType<AiDriver>())
            {
                Object.Destroy(driver.gameObject);
            }

            foreach (PlayerInputReader reader in Object.FindObjectsByType<PlayerInputReader>())
            {
                reader.enabled = false;
            }

            _track = Object.FindAnyObjectByType<TrackRoot>();
            _body = Object.FindAnyObjectByType<LapProgressTracker>().GetComponent<Rigidbody>();
            _warning = Object.FindAnyObjectByType<RaceHud>().transform.Find("Wrong Way").gameObject;
            _distance = 300f;
            _warnedSteps = 0;
        }

        /// <summary>Moves the car along the Track at a signed speed while it points at <paramref name="yaw"/>.</summary>
        private IEnumerator Travel(float speed, float yaw, float seconds)
        {
            for (float t = 0f; t < seconds; t += Time.fixedDeltaTime)
            {
                Pose pose = _track.SamplePose(_distance);
                _body.position = pose.position + Vector3.up * 0.05f;
                _body.rotation = pose.rotation * Quaternion.Euler(0f, yaw, 0f);
                _body.linearVelocity = pose.rotation * Vector3.forward * speed;
                _body.angularVelocity = Vector3.zero;
                _distance += speed * Time.fixedDeltaTime;
                yield return new WaitForFixedUpdate();
                yield return null;
                _warnedSteps += _warning.activeSelf ? 1 : 0;
            }
        }

        [UnityTest]
        public IEnumerator ReversingAroundTheTrackWarns()
        {
            yield return Load();

            yield return Travel(-8f, 0f, 1.2f);
            Assert.That(_warnedSteps, Is.Zero, "A brief reverse out of trouble must not warn.");

            yield return Travel(-8f, 0f, 2f);
            Assert.That(_warning.activeSelf, Is.True, "Reversing around the Track must warn.");
        }

        [UnityTest]
        public IEnumerator RollingBackwardsTheRightWayDoesNotWarn()
        {
            yield return Load();

            yield return Travel(12f, 180f, 3f);

            Assert.That(_warnedSteps, Is.Zero, "The car is travelling the right way, whichever way it points.");
        }
    }
}
