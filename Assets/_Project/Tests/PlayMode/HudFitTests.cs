using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using Unbounded.App;
using Unbounded.Core;
using Unbounded.Race;
using Unbounded.UI;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace Unbounded.Tests.PlayMode
{
    /// <summary>
    /// Draws the real HUD at screen shapes from 4:3 to 32:9 and checks that
    /// every line of text stays on the screen.
    /// </summary>
    public sealed class HudFitTests
    {
        private RenderTexture _screen;

        [TearDown]
        public void ReleaseTheScreen()
        {
            if (Camera.main != null)
            {
                Camera.main.targetTexture = null;
            }

            if (_screen != null)
            {
                Object.Destroy(_screen);
            }
        }

        [UnityTest]
        public IEnumerator EveryLineIsOnTheScreen(
            [Values("1024x768", "1280x1024", "1920x1200", "1920x1080", "2560x1080", "3440x1440", "3840x1080", "5120x1440")]
            string size)
        {
            string[] sides = size.Split('x');
            SceneManager.LoadScene("Main");
            yield return null;
            yield return null;

            RaceHud hud = Object.FindAnyObjectByType<RaceHud>();
            Object.FindAnyObjectByType<RaceController>().enabled = false;
            ShowOnAScreenOf(hud, int.Parse(sides[0]), int.Parse(sides[1]));

            hud.ShowStartLights(5, true);
            hud.ShowCountdown("GO!");
            hud.ShowHint("SPACE / B  HANDBRAKE    |    R / Y  RESET");
            hud.SetRaceTime(3599.99f);
            hud.SetBestLap(1199.99f, true);
            hud.transform.Find("Wrong Way").gameObject.SetActive(true);
            yield return AssertAllTextFits(hud, "race HUD at " + size);

            var standings = new List<string> { "You" };
            for (int i = 1; i <= RaceGrid.OpponentCount; i++)
            {
                standings.Add("Opponent " + i);
            }

            hud.ShowFinish(3599.99f, 1199.99f, true, new[] { 1200f, 1200f, 1199.99f }, true, standings);
            yield return AssertAllTextFits(hud, "finish screen at " + size);
            hud.HideFinish();

            hud.ShowPauseMenu(GameSettings.Default, 2, true, 1199.99f);
            yield return AssertAllTextFits(hud, "pause screen at " + size);
        }

        private void ShowOnAScreenOf(RaceHud hud, int width, int height)
        {
            _screen = new RenderTexture(width, height, 24);
            Camera.main.targetTexture = _screen;
            Canvas canvas = hud.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = Camera.main;
            canvas.planeDistance = 0.5f;
        }

        private static IEnumerator AssertAllTextFits(RaceHud hud, string where)
        {
            for (int i = 0; i < 3; i++)
            {
                yield return null;
            }

            Rect screen = ((RectTransform)hud.transform).rect;
            foreach (Text text in hud.GetComponentsInChildren<Text>())
            {
                // The drawn glyphs, because text may overflow its own box.
                foreach (UIVertex vertex in text.cachedTextGenerator.verts)
                {
                    Vector3 point = hud.transform.InverseTransformPoint(
                        text.transform.TransformPoint(vertex.position / text.pixelsPerUnit));
                    Assert.That(
                        point.x >= screen.xMin && point.x <= screen.xMax &&
                        point.y >= screen.yMin && point.y <= screen.yMax,
                        Is.True, text.name + " runs off the " + where + ": " + point + " is outside " + screen);
                }
            }
        }
    }
}
