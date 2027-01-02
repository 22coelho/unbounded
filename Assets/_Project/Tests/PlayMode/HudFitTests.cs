using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Unbounded.App;
using Unbounded.Core;
using Unbounded.Race;
using Unbounded.UI;
using Unbounded.Vehicle;
using UnityEngine;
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
            [Values("1024x768", "1280x1024", "1280x720", "1920x1200", "1920x1080", "2560x1080", "3440x1440", "3840x1080", "5120x1440")]
            string size)
        {
            string[] sides = size.Split('x');
            yield return MainScene.LoadRace();

            RaceHud hud = Object.FindAnyObjectByType<RaceHud>();
            Object.FindAnyObjectByType<RaceController>().enabled = false;
            ShowOnAScreenOf(hud, int.Parse(sides[0]), int.Parse(sides[1]));

            hud.ShowStartLights(5, true);
            hud.ShowCountdown("GO!");
            hud.ShowHint("SPACE / B  DRIFT    |    R / Y  RESET");
            hud.SetRaceTime(3599.99f);
            hud.SetLapTime(3599.99f);
            hud.SetBestLap(1199.99f, true);
            hud.ShowSplit(359999);
            string longest = LongestName();
            hud.SetGapAhead(longest, 0, 599);
            hud.SetGapBehind(longest, 2, 0);
            hud.transform.Find("Wrong Way").gameObject.SetActive(true);
            yield return AssertAllTextFits(hud, "race HUD at " + size);
            AssertNothingOverlaps(hud, size);

            // The widest rows: the longest name everywhere, a gap of over ten
            // minutes, and a car that is still racing.
            var results = new List<RaceResult> { new RaceResult("You", true, 3599.99f, 1199.99f) };
            for (int i = 1; i <= RaceGrid.OpponentCount; i++)
            {
                results.Add(new RaceResult(longest, false, i == RaceGrid.OpponentCount ? 0f : 4400f + i, 1200f));
            }

            hud.ShowFinish("NEON HARBOUR", 3599.99f, 1199.99f, new[] { 1200f, 1200f, 1199.99f }, true, results, 1);
            yield return AssertAllTextFits(hud, "finish screen at " + size);
            AssertTheFinishScreenIsTidy(hud, size);
            hud.HideFinish();

            hud.ShowPauseMenu("NEON HARBOUR", new GameSettings(1f, 2f), 2, true, 1199.99f);
            yield return AssertAllTextFits(hud, "pause screen at " + size);
            AssertTextStaysInItsBox(hud, hud.transform.Find("Pause Screen"), "pause screen at " + size);
        }

        /// <summary>Every line stays in the panel, the panel on the screen, and the car beside it in full view.</summary>
        [UnityTest]
        public IEnumerator TheCarScreenShowsItsTextAndTheWholeCar(
            [Values("1024x768", "1280x1024", "1280x720", "1920x1200", "1920x1080", "2560x1080", "3440x1440", "3840x1080", "5120x1440")]
            string size)
        {
            string[] sides = size.Split('x');
            yield return MainScene.LoadRace();

            RaceHud hud = Object.FindAnyObjectByType<RaceHud>();
            Object.FindAnyObjectByType<RaceController>().enabled = false;
            ShowOnAScreenOf(hud, int.Parse(sides[0]), int.Parse(sides[1]));

            CarScreen screen = Object.FindAnyObjectByType<CarScreen>();
            PlayerCarLook look = Object.FindAnyObjectByType<PlayerCarLook>();
            CarScreenPanel menu = screen.GetComponentInChildren<CarScreenPanel>(true);
            Canvas canvas = menu.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = Camera.main;
            canvas.planeDistance = 0.5f;
            screen.Open(look);

            var preview = Object.FindAnyObjectByType<CarPreviewCamera>();
            for (int body = 0; body < CarChoice.Bodies.Count; body++)
            {
                look.Show(new CarChoice(body, CarChoice.PaintCount - 1));
                for (int view = 0; view < 12; view++)
                {
                    // Once round the car, whatever the frame rate.
                    menu.Show(look.Choice);
                    preview.Step(30f / CarPreviewCamera.DegreesPerSecond, menu.Free);
                    for (int i = 0; i < 2; i++)
                    {
                        yield return null;
                    }

                    AssertTheMenuAndTheCarFit(menu, look.Choice.BodyName + " in view " + view + " at " + size);
                    if (view == 0)
                    {
                        AssertNoLineCoversAnother(menu, look.Choice.BodyName + " at " + size);
                        AssertTheBarsShow(menu, look.Choice);
                    }
                }
            }
        }

        /// <summary>The same for the main screen, on each row of both of its pages.</summary>
        [UnityTest]
        public IEnumerator TheMainScreenShowsItsTextAndTheWholeCar(
            [Values("1024x768", "1280x1024", "1280x720", "1920x1200", "1920x1080", "2560x1080", "3440x1440", "3840x1080", "5120x1440")]
            string size)
        {
            string[] sides = size.Split('x');
            yield return MainScene.LoadRace();

            RaceHud hud = Object.FindAnyObjectByType<RaceHud>();
            Object.FindAnyObjectByType<RaceController>().enabled = false;
            ShowOnAScreenOf(hud, int.Parse(sides[0]), int.Parse(sides[1]));

            MainScreen screen = Object.FindAnyObjectByType<MainScreen>();
            PlayerCarLook look = Object.FindAnyObjectByType<PlayerCarLook>();
            MainScreenPanel menu = screen.GetComponentInChildren<MainScreenPanel>(true);
            Canvas canvas = menu.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = Camera.main;
            canvas.planeDistance = 0.5f;
            screen.Open(look);
            menu.ShowBestLap(new CarChoice(2, 0), TrackChoice.NeonHarbour, true, 1199.99f);

            var preview = Object.FindAnyObjectByType<CarPreviewCamera>();
            for (int body = 0; body < CarChoice.Bodies.Count; body++)
            {
                look.Show(new CarChoice(body, 0));
                for (int view = 0; view < 2 * MainScreenPanel.Rows; view++)
                {
                    if (view < MainScreenPanel.Rows)
                    {
                        menu.ShowMain(look.Choice, new TrackChoice(body % TrackChoice.All.Count()), view);
                    }
                    else
                    {
                        menu.ShowSettings(new GameSettings(1f, 2f), view - MainScreenPanel.Rows);
                    }

                    preview.Step(45f / CarPreviewCamera.DegreesPerSecond, menu.Free);
                    for (int i = 0; i < 2; i++)
                    {
                        yield return null;
                    }

                    AssertTheMenuAndTheCarFit(menu, look.Choice.BodyName + " in view " + view + " at " + size);
                    AssertNoLineCoversAnother(menu, "view " + view + " at " + size);
                }
            }
        }

        /// <summary>Every Track's picture fills the screen, and its facts and map stay in the panel.</summary>
        [UnityTest]
        public IEnumerator TheTrackScreenShowsItsTextAndItsMap(
            [Values("1024x768", "1280x1024", "1280x720", "3840x1080")] string size)
        {
            string[] sides = size.Split('x');
            yield return MainScene.LoadRace();

            RaceHud hud = Object.FindAnyObjectByType<RaceHud>();
            Object.FindAnyObjectByType<RaceController>().enabled = false;
            ShowOnAScreenOf(hud, int.Parse(sides[0]), int.Parse(sides[1]));
            TrackScreen screen = Object.FindAnyObjectByType<TrackScreen>();
            TrackScreenPanel menu = screen.GetComponentInChildren<TrackScreenPanel>(true);
            Canvas canvas = menu.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = Camera.main;
            canvas.planeDistance = 0.5f;

            foreach (TrackChoice track in TrackChoice.All)
            {
                screen.Open(track, _ => 1199.99f);
                for (int i = 0; i < 3; i++)
                {
                    yield return null;
                }

                string where = track.Name + " at " + size;
                AssertTextStaysInItsBox(menu, menu.transform, where);
                AssertNoLineCoversAnother(menu, where);
                RawImage picture = menu.transform.Find("Picture Frame/Picture").GetComponent<RawImage>();
                Assert.That(picture.texture.width, Is.GreaterThan(1000), where + " has no picture.");
                AssertInside(BoxOf(menu, (RectTransform)picture.transform.parent),
                    Grown(BoxOf(menu, picture.rectTransform)), where);

                var map = menu.GetComponentInChildren<TrackOutline>();
                Rect room = map.rectTransform.rect;
                Assert.That(map.Points.Length, Is.GreaterThan(100));
                Assert.That(map.Points.All(room.Contains), Is.True, where + ": the map leaves its place.");
            }
        }

        private static void AssertTheMenuAndTheCarFit(MenuPanel menu, string where)
        {
            AssertTextStaysInItsBox(menu, menu.transform, where);
            Rect car = CarBox(menu.transform);
            AssertInside(car, ((RectTransform)menu.transform).rect, where);
            foreach (Image box in menu.GetComponentsInChildren<Image>())
            {
                Rect taken = BoxOf(menu.transform, box.rectTransform);
                Assert.That(car.Overlaps(taken), Is.False, where + ": " + car + " is behind " + box.name + " " + taken);
            }
        }

        /// <summary>Each bar stands beside its name, inside the panel, and as long as the car is good at it.</summary>
        private static void AssertTheBarsShow(MenuPanel menu, CarChoice car)
        {
            Rect panel = BoxOf(menu.transform, (RectTransform)menu.transform.Find("Panel"));
            for (int i = 0; i < CarStats.Count; i++)
            {
                string stat = CarStats.Names[i];
                var bar = (RectTransform)menu.transform.Find("Panel/" + stat + " Bar");
                Rect box = BoxOf(menu.transform, bar);
                Rect name = DrawnBox(menu.transform, menu.transform.Find("Panel/" + stat).GetComponent<Text>());
                Rect fill = BoxOf(menu.transform, (RectTransform)bar.Find("Fill"));
                AssertInside(box, panel, stat + " bar");
                Assert.That(name.xMax, Is.LessThan(box.xMin), stat + " runs into its bar.");
                Assert.That(box.center.y, Is.InRange(name.yMin, name.yMax), stat + " is not beside its bar.");
                Assert.That(fill.width / box.width,
                    Is.EqualTo(CarStats.For(car).Bar(i)).Within(0.01f), car.BodyName + " " + stat);
            }
        }

        private static void AssertNoLineCoversAnother(MenuPanel menu, string where)
        {
            var boxes = new List<(string Name, Rect Box)>();
            foreach (Text text in menu.GetComponentsInChildren<Text>())
            {
                if (text.text.Length > 0)
                {
                    boxes.Add((text.name, DrawnBox(menu.transform, text)));
                }
            }

            foreach (Image beside in menu.GetComponentsInChildren<Image>())
            {
                if (beside.name == "Swatch" || beside.name == "Bar 0")
                {
                    boxes.Add((beside.name, BoxOf(menu.transform, beside.rectTransform)));
                }
            }

            for (int a = 0; a < boxes.Count; a++)
            {
                for (int b = a + 1; b < boxes.Count; b++)
                {
                    Assert.That(boxes[a].Box.Overlaps(boxes[b].Box), Is.False,
                        boxes[a].Name + " and " + boxes[b].Name + " overlap, " + where);
                }
            }
        }

        /// <summary>Every line stays in the box it is written on, and every box on the screen.</summary>
        private static void AssertTextStaysInItsBox(Component canvas, Transform part, string where)
        {
            foreach (Text text in part.GetComponentsInChildren<Text>())
            {
                if (text.text.Length == 0)
                {
                    continue;
                }

                Image box = text.transform.parent.GetComponentInParent<Image>();
                Rect around = BoxOf(canvas, box.rectTransform);
                string what = box.name + "/" + text.name + ", " + where;
                AssertInside(DrawnBox(canvas, text), around, what);
                AssertInside(around, Grown(((RectTransform)canvas.transform).rect), what);
            }
        }

        private static Rect Grown(Rect rect) =>
            Rect.MinMaxRect(rect.xMin - 0.1f, rect.yMin - 0.1f, rect.xMax + 0.1f, rect.yMax + 0.1f);

        private static void AssertInside(Rect inner, Rect outer, string what) =>
            Assert.That(inner.xMin >= outer.xMin && inner.xMax <= outer.xMax &&
                        inner.yMin >= outer.yMin && inner.yMax <= outer.yMax, Is.True,
                what + ": " + inner + " leaves " + outer);

        private static string LongestName()
        {
            string longest = string.Empty;
            for (int i = 0; i < RaceGrid.OpponentCount; i++)
            {
                longest = RaceGrid.NameFor(i).Length > longest.Length ? RaceGrid.NameFor(i) : longest;
            }

            return longest;
        }

        /// <summary>
        /// The smallest window the game is meant for. The capital letters must
        /// be tall enough to read without looking away from the Road for long.
        /// </summary>
        [UnityTest]
        public IEnumerator TheLapAndPositionReadAt720p()
        {
            yield return MainScene.LoadRace();

            RaceHud hud = Object.FindAnyObjectByType<RaceHud>();
            ShowOnAScreenOf(hud, 1280, 720);
            yield return AssertAllTextFits(hud, "race HUD at 1280x720");

            float pixels = 720f / ((RectTransform)hud.transform).rect.height;
            foreach (string name in new[] { "Lap Counter", "Position" })
            {
                float height = DrawnBox(hud, hud.transform.Find(name).GetComponent<Text>()).height * pixels;
                Assert.That(height, Is.GreaterThan(29f), name + " is only " + height + " pixels tall.");
            }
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

        /// <summary>Checks that no HUD item is drawn over another, over the car, or over the start lights.</summary>
        private static void AssertNothingOverlaps(RaceHud hud, string size)
        {
            var boxes = new List<(string Name, Rect Box)> { ("the car", CarBox(hud)) };
            foreach (Text text in hud.GetComponentsInChildren<Text>())
            {
                // The start message and the hint are shown over the Road on purpose.
                if (text.name != "Countdown" && text.name != "Control Hint")
                {
                    boxes.Add((text.name, DrawnBox(hud, text)));
                }
            }

            foreach (string name in new[] { "Nitro Meter", "Start Lights", "Track Map" })
            {
                boxes.Add((name, BoxOf(hud, (RectTransform)hud.transform.Find(name))));
            }

            for (int a = 0; a < boxes.Count; a++)
            {
                for (int b = a + 1; b < boxes.Count; b++)
                {
                    Assert.That(boxes[a].Box.Overlaps(boxes[b].Box), Is.False,
                        boxes[a].Name + " " + boxes[a].Box + " and " + boxes[b].Name + " " + boxes[b].Box +
                        " overlap at " + size);
                }
            }
        }

        /// <summary>
        /// Every line of the finish screen has its own place, inside its row if
        /// it is in the table, and nothing of the race HUD shows through it.
        /// </summary>
        private static void AssertTheFinishScreenIsTidy(RaceHud hud, string size)
        {
            Transform screen = hud.transform.Find("Finish Screen");
            var boxes = new List<(string Name, Rect Box)>();
            foreach (Text text in screen.GetComponentsInChildren<Text>())
            {
                Rect box = DrawnBox(hud, text);
                boxes.Add((text.transform.parent.name + "/" + text.name, box));
                if (text.transform.parent.parent.name == "Results")
                {
                    Rect row = BoxOf(hud, (RectTransform)text.transform.parent);
                    Assert.That(box.xMin >= row.xMin && box.xMax <= row.xMax &&
                                box.yMin >= row.yMin && box.yMax <= row.yMax, Is.True,
                        boxes[^1].Name + " leaves its row at " + size);
                }
            }

            for (int a = 0; a < boxes.Count; a++)
            {
                for (int b = a + 1; b < boxes.Count; b++)
                {
                    Assert.That(boxes[a].Box.Overlaps(boxes[b].Box), Is.False,
                        boxes[a].Name + " and " + boxes[b].Name + " overlap at " + size);
                }
            }

            AssertTextStaysInItsBox(hud, screen, "finish screen at " + size);
            foreach (string name in new[] { "Track Map", "Nitro Meter", "Race Timer" })
            {
                Assert.That(hud.transform.Find(name).GetComponent<CanvasGroup>().alpha, Is.Zero, name + " shows through.");
            }
        }

        /// <summary>Where the letters of a text are drawn, in HUD units; its own box may be larger or smaller.</summary>
        private static Rect DrawnBox(Component hud, Text text)
        {
            var points = new List<Vector3>();
            IList<UIVertex> vertices = text.cachedTextGenerator.verts;
            for (int i = 0; i + 3 < vertices.Count; i += 4)
            {
                // Spaces, and the end of the text, are quads without an area.
                if ((vertices[i].position - vertices[i + 2].position).sqrMagnitude < 0.01f)
                {
                    continue;
                }

                for (int corner = 0; corner < 4; corner++)
                {
                    points.Add(text.transform.TransformPoint(vertices[i + corner].position / text.pixelsPerUnit));
                }
            }

            Assert.That(points, Is.Not.Empty, text.name + " draws nothing.");
            return Around(hud, points);
        }

        private static Rect BoxOf(Component hud, RectTransform rect)
        {
            var corners = new Vector3[4];
            rect.GetWorldCorners(corners);
            return Around(hud, corners);
        }

        private static Rect CarBox(Component hud)
        {
            Camera camera = Camera.main;
            var hudRect = (RectTransform)hud.transform;
            var points = new List<Vector3>();
            foreach (Renderer part in GameObject.FindGameObjectWithTag("Player")
                         .GetComponentsInChildren<MeshRenderer>())
            {
                for (int corner = 0; corner < 8; corner++)
                {
                    Vector3 sign = new Vector3((corner & 1) * 2 - 1, (corner & 2) - 1, (corner >> 2) * 2 - 1);
                    Vector3 view = camera.WorldToViewportPoint(
                        part.bounds.center + Vector3.Scale(part.bounds.extents, sign));
                    points.Add(hudRect.TransformPoint(Rect.NormalizedToPoint(hudRect.rect, view)));
                }
            }

            return Around(hud, points);
        }

        private static Rect Around(Component hud, IEnumerable<Vector3> worldPoints)
        {
            Vector2 min = Vector2.positiveInfinity;
            Vector2 max = Vector2.negativeInfinity;
            foreach (Vector3 world in worldPoints)
            {
                Vector2 point = hud.transform.InverseTransformPoint(world);
                min = Vector2.Min(min, point);
                max = Vector2.Max(max, point);
            }

            return Rect.MinMaxRect(min.x, min.y, max.x, max.y);
        }
    }
}
