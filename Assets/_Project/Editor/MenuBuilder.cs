using System.IO;
using System.Linq;
using Unbounded.App;
using Unbounded.Core;
using Unbounded.Race;
using Unbounded.UI;
using Unbounded.Vehicle;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace Unbounded.Editor
{
    /// <summary>
    /// Builds the menus: the main, car, and Track screens, each on a canvas of
    /// its own, and the pause and finish screens on the HUD's. They look like
    /// the graphics of a race on television, in the red and black of the game's
    /// icon: a strip at the top left, a row of tiles, and the keys along the
    /// bottom. Sizes are for a screen of 1920 by 1080, and what stands side by
    /// side shares the width, so the row fits from 4:3 to 32:9.
    /// </summary>
    internal static class MenuBuilder
    {
        private const string Folder = "Assets/_Project/Art/Menus/";
        private const string FontFolder = Folder + "Fonts/SairaCondensed-";

        private const float Side = 64f;
        private const float StripHeight = 96f;
        private const float FooterHeight = 92f;
        private const float RowBottom = 98f;
        private const float Gap = 6f;
        private const float TileHeight = 164f;
        private const float PickHeight = 96f;
        private const float Inset = 30f;
        private const float LeftWidth = 520f;

        private static readonly Color Divider = new Color32(0x4A, 0x3D, 0x41, 0xFF);
        private static readonly Color RowLine = new Color32(0x33, 0x28, 0x2B, 0xFF);
        private static readonly Color StartLine = new Color32(0xF2, 0x3A, 0x45, 0xFF);

        // What stands to the right of a tile's value.
        private const float SwatchSize = 38f;
        private const int MeterBars = 10;
        private const float MeterWidth = MeterBars * 15f - 4f;

        /// <summary>The keys of a hint: a letter for an arrow, or the name on the key.</summary>
        private static readonly (string Keys, string Text) Select = ("l r", "Select");
        private static readonly (string Keys, string Text) Change = ("u d", "Change");
        private static readonly (string Keys, string Text) Confirm = ("ENTER A", "Confirm");
        private static readonly (string Keys, string Text) Back = ("ESC B", "Back");

        private static Font SemiBold => LoadFont("SemiBold");

        private static Font Bold => LoadFont("Bold");

        private static Font ExtraBold => LoadFont("ExtraBold");

        /// <summary>The picture of a Track, which <see cref="TrackPictures"/> takes.</summary>
        public static string PictureOf(TrackChoice track) =>
            Folder + "Tracks/" + MenuPanel.Title(track.Name).Replace(" ", "") + ".jpg";

        public static MainScreen CreateMainScreen(CarPreviewCamera preview)
        {
            var screen = new GameObject("Main Screen").AddComponent<MainScreen>();
            GameObject canvas = CreateCanvas(screen.transform, "Main Menu");

            RectTransform main = Fill(Part(canvas.transform, "Main"));
            RectTransform top = Strip(main, "UNBOUNDED", out Text[] facts, "Best lap");
            RectTransform bottom = Row(main, TileHeight, 1.4f, 1.3f, 1.5f, 1f, 0.8f);
            MenuTile[] tiles =
            {
                Tile(bottom, 0, "Start", RaceState.DefaultLaps + " laps, " + (RaceGrid.OpponentCount + 1) + " cars", "START RACE"),
                Tile(bottom, 1, "Car", "Your car", "VELARCA", swatch: true),
                Tile(bottom, 2, "Track", "Track", "GREEN VALLEY"),
                Tile(bottom, 3, "Settings", "Sound and steering", "SETTINGS"),
                Tile(bottom, 4, "Quit", "Leave the game", "QUIT")
            };
            Footer(main, Select, Confirm, ("Q", "Quit"));

            RectTransform settings = Fill(Part(canvas.transform, "Settings"));
            Strip(settings, "SETTINGS", out _);
            RectTransform row = Row(settings, TileHeight, 1.35f, 1.35f, 1.3f, 0.8f);
            MenuTile[] settingTiles =
            {
                Tile(row, 0, "Volume", "Volume", "100%", meter: true),
                Tile(row, 1, "Steering", "Steering", "1.00x", meter: true),
                Tile(row, 2, "Clear Best Lap", "Best lap", "CLEAR BEST LAP"),
                Tile(row, 3, "Back", "Main menu", "BACK")
            };
            Footer(settings, Select, Change, Confirm, Back);

            var menu = canvas.AddComponent<MainScreenPanel>();
            menu.Configure(top, bottom, main.gameObject, settings.gameObject, tiles, settingTiles, facts[0]);
            canvas.SetActive(false);

            screen.Configure(menu, preview);
            EditorUtility.SetDirty(screen);
            return screen;
        }

        public static CarScreen CreateCarScreen(CarPreviewCamera preview)
        {
            var screen = new GameObject("Car Screen").AddComponent<CarScreen>();
            GameObject canvas = CreateCanvas(screen.transform, "Car Menu");
            Strip(canvas.transform, "YOUR CAR", out _);

            RectTransform side = Box(canvas.transform, "Panel", MenuPanel.Black).rectTransform;
            Place(side, Side, 172f, LeftWidth, 612f);
            const float left = 32f;
            const float width = LeftWidth - 2f * left;
            Text name = Write(side, "Name", ExtraBold, 76, TextAnchor.MiddleLeft);
            Place(name.rectTransform, left, 28f, 350f, 80f);
            Text count = Write(side, "Count", SemiBold, 28, TextAnchor.MiddleRight, MenuPanel.Muted);
            Place(count.rectTransform, left + width - 120f, 42f, 120f, 60f);

            var bars = new RectTransform[CarStats.Count];
            for (int i = 0; i < bars.Length; i++)
            {
                float y = 128f + i * 54f;
                Text stat = Write(side, CarStats.Names[i], SemiBold, 28, TextAnchor.MiddleLeft);
                stat.text = Sentence(CarStats.Names[i]);
                Place(stat.rectTransform, left, y, 176f, 34f);

                Image bar = Box(side, CarStats.Names[i] + " Bar", new Color(1f, 1f, 1f, 0.2f));
                Place(bar.rectTransform, left + 196f, y + 8f, width - 196f, 18f);
                bars[i] = Fill(Box(bar.transform, "Fill", Color.white).rectTransform);
            }

            Place(Box(side, "Line", Divider).rectTransform, left, 452f, width, 2f);
            Arrows(side, "Colour Arrows").anchoredPosition = new Vector2(left, -478f);
            Text colour = Write(side, "Colour", SemiBold, 28, TextAnchor.MiddleLeft);
            colour.text = "Colour";
            Place(colour.rectTransform, left + 60f, 472f, 150f, 34f);
            Text paint = Write(side, "Paint", SemiBold, 28, TextAnchor.MiddleRight);
            Place(paint.rectTransform, left + width - 220f, 472f, 220f, 34f);

            var rings = new Image[CarChoice.PaintCount];
            for (int i = 0; i < rings.Length; i++)
            {
                const float ring = 50f;
                float x = left + i * (width - ring) / (rings.Length - 1);
                rings[i] = Box(side, "Ring " + i, Color.white);
                Place(rings[i].rectTransform, x, 530f, ring, ring);
                Image space = Box(side, "Space " + i, MenuPanel.Black);
                Place(space.rectTransform, x + 4f, 534f, ring - 8f, ring - 8f);
                Image swatch = Box(side, "Swatch " + i, new CarChoice(0, i).Color);
                Place(swatch.rectTransform, x + 8f, 538f, ring - 16f, ring - 16f);
            }

            RectTransform row = Row(canvas.transform, PickHeight, CarChoice.Bodies.Select(_ => 1f).ToArray());
            MenuTile[] cars = CarChoice.Bodies.Select((body, i) => Pick(row, i, body, 33, TextAnchor.MiddleCenter)).ToArray();
            RectTransform footer = Footer(canvas.transform, ("l r", "Car"), ("u d", "Colour"), ("ENTER A", "Done"), Back);
            Done(footer);

            var menu = canvas.AddComponent<CarScreenPanel>();
            menu.Configure(side, row, cars, name, count, paint, rings, bars);
            canvas.SetActive(false);

            screen.Configure(menu, preview);
            EditorUtility.SetDirty(screen);
            return screen;
        }

        public static TrackScreen CreateTrackScreen()
        {
            var screen = new GameObject("Track Screen").AddComponent<TrackScreen>();
            GameObject canvas = CreateCanvas(screen.transform, "Track Menu");

            // Everything above the footer, whatever the shape of the screen.
            RectTransform frame = Fill(Box(canvas.transform, "Picture Frame", MenuPanel.Black).rectTransform);
            frame.offsetMin = new Vector2(0f, FooterHeight);
            RawImage picture = Part(frame, "Picture").gameObject.AddComponent<RawImage>();
            picture.raycastTarget = false;
            var fitter = picture.gameObject.AddComponent<AspectRatioFitter>();
            fitter.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
            fitter.aspectRatio = 16f / 9f;

            Strip(canvas.transform, "TRACK", out _);
            RectTransform side = Box(canvas.transform, "Panel", MenuPanel.Black).rectTransform;
            Place(side, Side, 172f, LeftWidth, 614f);
            const float left = 32f;
            const float width = LeftWidth - 2f * left;

            var map = Part(side, "Map").gameObject.AddComponent<TrackOutline>();
            map.raycastTarget = false;
            map.SetStartColor(StartLine);
            Place(map.rectTransform, left + width / 2f, 24f + 149f, width, 298f);
            map.rectTransform.pivot = new Vector2(0.5f, 0.5f);

            Text about = Write(side, "About", SemiBold, 29, TextAnchor.UpperLeft);
            about.horizontalOverflow = HorizontalWrapMode.Wrap;
            about.lineSpacing = 0.75f;
            Place(about.rectTransform, left, 332f, width, 76f);

            Text length = Fact("Lap", 0f, 430f);
            Text corners = Fact("Corners", width / 2f, 430f);
            Text race = Fact("Race", 0f, 514f);
            race.text = RaceState.DefaultLaps + " laps";
            Text bestLap = Fact("Best lap", width / 2f, 514f);

            RectTransform row = Row(canvas.transform, PickHeight, TrackChoice.All.Select(_ => 1f).ToArray());
            MenuTile[] tracks = TrackChoice.All
                .Select((track, i) => Pick(row, i, track.Name, 44, TextAnchor.MiddleLeft)).ToArray();
            RectTransform footer = Footer(canvas.transform, ("l r", "Track"), ("ENTER A", "Done"), Back);
            Text done = Done(footer);

            var pictures = TrackChoice.All
                .Select(track => AssetDatabase.LoadAssetAtPath<Texture2D>(PictureOf(track))).ToArray();
            var menu = canvas.AddComponent<TrackScreenPanel>();
            menu.Configure(side, row, tracks, picture, pictures, map, about, length, corners, bestLap, done);
            canvas.SetActive(false);

            screen.Configure(menu);
            EditorUtility.SetDirty(screen);
            return screen;

            Text Fact(string label, float x, float y)
            {
                Text caption = Write(side, label + " Label", SemiBold, 24, TextAnchor.MiddleLeft, MenuPanel.Muted);
                caption.text = label;
                Place(caption.rectTransform, left + x, y, width / 2f, 28f);
                Text value = Write(side, label, ExtraBold, 42, TextAnchor.MiddleLeft);
                Place(value.rectTransform, left + x, y + 28f, width / 2f, 46f);
                return value;
            }
        }

        public static PausePanel CreatePauseScreen(Transform hud)
        {
            RectTransform screen = Overlay(hud, "Pause Screen");
            Strip(screen, "PAUSED", out Text[] facts, "Lap", "Position", "Time", "Best lap");
            RectTransform row = Row(screen, TileHeight, 1.15f, 1.15f, 1.25f, 1.25f, 1.1f);
            MenuTile[] tiles =
            {
                Tile(row, 0, "Resume", "Green Valley", "RESUME"),
                Tile(row, 1, "Restart", "From the grid", "RESTART"),
                Tile(row, 2, "Volume", "Volume", "100%", meter: true),
                Tile(row, 3, "Steering", "Steering", "1.00x", meter: true),
                Tile(row, 4, "Main Menu", "Leave the race", "MAIN MENU")
            };
            Footer(screen, Select, Change, Confirm, ("ESC START", "Resume"), ("Q", "Quit"));

            var panel = screen.gameObject.AddComponent<PausePanel>();
            panel.Configure(tiles, facts[0], facts[1], facts[2], facts[3]);
            screen.gameObject.SetActive(false);
            return panel;
        }

        public static FinishPanel CreateFinishScreen(Transform hud)
        {
            const float top = 212f;
            RectTransform screen = Overlay(hud, "Finish Screen");
            Strip(screen, "RACE COMPLETE", out Text[] facts, "Track");
            ResultsTable results = CreateResults(screen, top);

            // The player's own Race, to the right of the table.
            const float inset = 36f;
            RectTransform own = Box(screen, "Your Race", MenuPanel.Black).rectTransform;
            own.anchorMin = new Vector2(0.625f, 1f);
            own.anchorMax = new Vector2(1f, 1f);
            own.pivot = new Vector2(0.5f, 1f);
            own.offsetMin = new Vector2(0f, -top - 520f);
            own.offsetMax = new Vector2(-Side, -top);

            Text place = Write(own, "Place", ExtraBold, 270, TextAnchor.MiddleLeft);
            Place(place.rectTransform, inset, 32f, 150f, 220f);
            Text ending = Write(own, "Ending", ExtraBold, 84, TextAnchor.MiddleLeft);
            Place(ending.rectTransform, inset + 146f, 40f, 90f, 84f);
            Text label = Write(own, "Time Label", SemiBold, 26, TextAnchor.MiddleRight, MenuPanel.Muted);
            label.text = "Your time";
            Stretch(label.rectTransform, inset + 200f, 150f, inset, 30f);
            Text time = Write(own, "Time", ExtraBold, 72, TextAnchor.MiddleRight);
            Stretch(time.rectTransform, inset + 200f, 180f, inset, 76f);

            var laps = new Text[RaceState.DefaultLaps];
            var tags = new GameObject[laps.Length];
            for (int i = 0; i < laps.Length; i++)
            {
                float y = 320f + i * 56f;
                Stretch(Box(own, "Line " + (i + 1), Divider).rectTransform, inset, y, inset, 2f);
                Text number = Write(own, "Lap " + (i + 1) + " Label", SemiBold, 36, TextAnchor.MiddleLeft);
                number.text = "Lap " + (i + 1);
                Stretch(number.rectTransform, inset, y, inset, 56f);
                laps[i] = Write(own, "Lap " + (i + 1), Bold, 36, TextAnchor.MiddleRight);
                Stretch(laps[i].rectTransform, inset, y, inset, 56f);

                RectTransform tag = Box(own, "Tag " + (i + 1), Color.white).rectTransform;
                tag.anchorMin = tag.anchorMax = tag.pivot = Vector2.one;
                tag.anchoredPosition = new Vector2(-inset - 138f, -y - 11f);
                tag.sizeDelta = new Vector2(108f, 34f);
                Text best = Write(tag, "Text", Bold, 24, TextAnchor.MiddleCenter, MenuPanel.Black);
                best.text = "New best";
                Fill(best.rectTransform);
                tags[i] = tag.gameObject;
            }

            RectTransform row = Row(screen, TileHeight, 1.4f, 1f, 1f);
            MenuTile[] tiles =
            {
                Tile(row, 0, "Again", "Same car and track", "RACE AGAIN"),
                Tile(row, 1, "Main Menu", "Change car or track", "MAIN MENU"),
                Tile(row, 2, "Quit", "Leave the game", "QUIT")
            };
            Footer(screen, Select, Confirm, ("R Y", "Race again"), ("ESC START", "Main menu"), ("Q", "Quit"));

            var panel = screen.gameObject.AddComponent<FinishPanel>();
            panel.Configure(tiles, results, facts[0], place, ending, time, laps, tags);
            screen.gameObject.SetActive(false);
            return panel;
        }

        private static ResultsTable CreateResults(Transform screen, float top)
        {
            RectTransform table = Part(screen, "Results");
            table.anchorMin = new Vector2(0f, 1f);
            table.anchorMax = new Vector2(0.605f, 1f);
            table.pivot = new Vector2(0.5f, 1f);
            table.offsetMin = new Vector2(Side, -top - 496f);
            table.offsetMax = new Vector2(0f, -top);

            ResultsTable.Row header = ResultsRow("Header", 0f, 52f, 26, MenuPanel.Muted);
            header.Place.text = "Pos";
            header.Driver.text = "Driver";
            header.Time.text = "Time";
            header.BestLap.text = "Best lap";

            var rows = new ResultsTable.Row[RaceGrid.OpponentCount + 1];
            for (int i = 0; i < rows.Length; i++)
            {
                rows[i] = ResultsRow("Row " + (i + 1), 52f + i * 74f, 74f, 40, Color.white);
                Stretch(Box(rows[i].Background.transform, "Line", RowLine).rectTransform, 0f, 0f, 0f, 4f);
            }

            var results = table.gameObject.AddComponent<ResultsTable>();
            results.Configure(rows);
            return results;

            // Every column is its own text, so they line up in any font.
            ResultsTable.Row ResultsRow(string name, float y, float height, int size, Color color)
            {
                Image background = Box(table, name, MenuPanel.Black);
                Stretch(background.rectTransform, 0f, y, 0f, height);
                return new ResultsTable.Row
                {
                    Background = background,
                    Place = Cell("Place", 0f, 0.1f, TextAnchor.MiddleCenter, 0f, true),
                    Driver = Cell("Driver", 0.1f, 0.48f, TextAnchor.MiddleLeft, 24f, true),
                    Time = Cell("Time", 0.48f, 0.76f, TextAnchor.MiddleRight, 20f, false),
                    BestLap = Cell("Best Lap", 0.76f, 1f, TextAnchor.MiddleRight, 24f, false)
                };

                Text Cell(string column, float from, float to, TextAnchor alignment, float inset, bool heavy)
                {
                    Text cell = Write(background.transform, column,
                        heavy && size > 30 ? ExtraBold : SemiBold, size, alignment, color);
                    cell.rectTransform.anchorMin = new Vector2(from, 0f);
                    cell.rectTransform.anchorMax = new Vector2(to, 1f);
                    cell.rectTransform.offsetMin = new Vector2(inset, 0f);
                    cell.rectTransform.offsetMax = new Vector2(-inset, 0f);
                    return cell;
                }
            }
        }

        /// <summary>The black strip at the top left: the game's mark, the title, and facts beside it.</summary>
        private static RectTransform Strip(Transform parent, string title, out Text[] facts, params string[] labels)
        {
            RectTransform strip = Box(parent, "Strip", MenuPanel.Black).rectTransform;
            Place(strip, Side, Side, 0f, StripHeight);
            LineUp(strip.gameObject, 0f, 0, 0);
            strip.gameObject.AddComponent<ContentSizeFitter>().horizontalFit = ContentSizeFitter.FitMode.PreferredSize;

            Image mark = Box(strip, "Mark", MenuPanel.Red);
            Size(mark.gameObject, 104f, StripHeight);
            RawImage u = Picture(mark.transform, "U", "Mark.png");
            u.rectTransform.sizeDelta = new Vector2(76f, 57f);

            RectTransform titleBox = Part(strip, "Title Box");
            LineUp(titleBox.gameObject, 0f, 34, 34);
            Text name = Write(titleBox, "Title", ExtraBold, 64, TextAnchor.MiddleLeft);
            name.text = title;
            Size(name.gameObject, -1f, StripHeight);

            facts = new Text[labels.Length];
            for (int i = 0; i < labels.Length; i++)
            {
                RectTransform fact = Part(strip, labels[i]);
                var column = fact.gameObject.AddComponent<VerticalLayoutGroup>();
                column.padding = new RectOffset(30, 30, 15, 15);
                column.childControlWidth = true;
                column.childControlHeight = true;
                column.childForceExpandHeight = false;
                column.childForceExpandWidth = false;

                RectTransform line = Box(fact, "Line", Divider).rectTransform;
                line.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
                line.anchorMin = Vector2.zero;
                line.anchorMax = new Vector2(0f, 1f);
                line.pivot = new Vector2(0f, 0.5f);
                line.sizeDelta = new Vector2(2f, 0f);

                Text label = Write(fact, "Label", SemiBold, 22, TextAnchor.MiddleLeft, MenuPanel.Muted);
                label.text = labels[i];
                Size(label.gameObject, -1f, 26f);
                facts[i] = Write(fact, "Value", Bold, 36, TextAnchor.MiddleLeft);
                facts[i].text = "--:--.--";
                Size(facts[i].gameObject, -1f, 40f);
            }

            return strip;
        }

        /// <summary>An empty row of places, as wide as the screen, that share it in the given parts.</summary>
        private static RectTransform Row(Transform parent, float height, params float[] shares)
        {
            RectTransform row = Part(parent, "Row");
            row.anchorMin = Vector2.zero;
            row.anchorMax = new Vector2(1f, 0f);
            row.pivot = new Vector2(0.5f, 0f);
            row.offsetMin = new Vector2(Side, RowBottom);
            row.offsetMax = new Vector2(-Side, RowBottom + height);

            float whole = shares.Sum();
            float gaps = Gap * (shares.Length - 1);
            float from = 0f;
            for (int i = 0; i < shares.Length; i++)
            {
                float to = from + shares[i] / whole;
                RectTransform place = Part(row, "Place");
                place.anchorMin = new Vector2(from, 0f);
                place.anchorMax = new Vector2(to, 1f);
                place.offsetMin = new Vector2(i * Gap - gaps * from, 0f);
                place.offsetMax = new Vector2(i * Gap - gaps * to, 0f);
                from = to;
            }

            return row;
        }

        private static MenuTile Tile(RectTransform row, int place, string name, string caption, string value,
            bool swatch = false, bool meter = false)
        {
            Image background = TileBox(row, place, name);
            Text label = Write(background.transform, "Caption", SemiBold, 26, TextAnchor.MiddleLeft, MenuPanel.Muted);
            label.text = caption;
            Shrink(label, 18);
            Stretch(label.rectTransform, Inset, 15f, Inset + (meter ? 60f : 0f), 44f);

            float beside = swatch ? SwatchSize + 16f : meter ? MeterWidth + 16f : 0f;
            Text text = Write(background.transform, "Value", ExtraBold, 46, TextAnchor.MiddleLeft);
            text.text = value;
            Shrink(text, 30);
            Stretch(text.rectTransform, Inset, 64f, Inset + beside, 100f);

            Image colour = null;
            if (swatch)
            {
                colour = Box(background.transform, "Swatch", Color.white);
                Beside(colour.rectTransform, 0f, SwatchSize, SwatchSize);
            }

            Image[] bars = null;
            GameObject arrows = null;
            if (meter)
            {
                bars = new Image[MeterBars];
                for (int i = 0; i < MeterBars; i++)
                {
                    bars[i] = Box(background.transform, "Bar " + i, Color.white);
                    Beside(bars[i].rectTransform, (MeterBars - 1 - i) * 15f, 11f, 34f);
                }

                RectTransform pair = Arrows(background.transform, "Arrows");
                pair.anchorMin = pair.anchorMax = pair.pivot = Vector2.one;
                pair.anchoredPosition = new Vector2(-Inset, -26f);
                arrows = pair.gameObject;
            }

            var tile = background.gameObject.AddComponent<MenuTile>();
            tile.Configure(background, label, text, 46, 56, colour, bars, arrows);
            return tile;

            void Beside(RectTransform part, float x, float width, float height)
            {
                part.anchorMin = part.anchorMax = new Vector2(1f, 0f);
                part.pivot = new Vector2(1f, 0.5f);
                part.anchoredPosition = new Vector2(-Inset - x, 50f);
                part.sizeDelta = new Vector2(width, height);
            }
        }

        /// <summary>A lower tile with a name only, for a choice out of many.</summary>
        private static MenuTile Pick(RectTransform row, int place, string name, int size, TextAnchor alignment)
        {
            Image background = TileBox(row, place, name);
            Text text = Write(background.transform, "Value", ExtraBold, size, alignment);
            text.text = name;
            Shrink(text, 20);
            float inset = alignment == TextAnchor.MiddleCenter ? 4f : Inset;
            Stretch(text.rectTransform, inset, 0f, inset, PickHeight);
            var tile = background.gameObject.AddComponent<MenuTile>();
            tile.Configure(background, null, text, size, size, null, null, null);
            return tile;
        }

        private static Image TileBox(RectTransform row, int place, string name)
        {
            Transform slot = row.Find("Place");
            slot.name = name;
            Image background = slot.gameObject.AddComponent<Image>();
            background.raycastTarget = false;
            slot.SetSiblingIndex(place);
            return background;
        }

        /// <summary>The black bar along the bottom that says what each key does here.</summary>
        private static RectTransform Footer(Transform parent, params (string Keys, string Text)[] hints)
        {
            RectTransform footer = Box(parent, "Footer", MenuPanel.Black).rectTransform;
            footer.anchorMin = Vector2.zero;
            footer.anchorMax = new Vector2(1f, 0f);
            footer.pivot = new Vector2(0.5f, 0f);
            footer.offsetMin = Vector2.zero;
            footer.offsetMax = new Vector2(0f, FooterHeight);
            RectTransform line = Part(footer, "Hints");
            line.anchorMin = Vector2.zero;
            line.anchorMax = new Vector2(0f, 1f);
            line.pivot = new Vector2(0f, 0.5f);
            line.anchoredPosition = new Vector2(Side, 0f);
            line.sizeDelta = Vector2.zero;
            LineUp(line.gameObject, 48f, 0, 0);
            line.gameObject.AddComponent<ContentSizeFitter>().horizontalFit = ContentSizeFitter.FitMode.PreferredSize;

            foreach ((string keys, string text) in hints)
            {
                RectTransform hint = Part(line, text);
                LineUp(hint.gameObject, 10f, 0, 0);
                foreach (string key in keys.Split(' '))
                {
                    Key(hint, key);
                }

                Text label = Write(hint, "Text", SemiBold, 26, TextAnchor.MiddleLeft);
                label.text = text;
                Size(label.gameObject, -1f, 40f);
            }

            return footer;
        }

        private static void Key(Transform hint, string key)
        {
            const float edge = 2f;
            Image box = Box(hint, "Key " + key, Color.white);
            bool arrow = "lrud".Contains(key);
            LineUp(box.gameObject, 0f, 12, 12);
            RectTransform inside = Box(box.transform, "Inside", MenuPanel.Black).rectTransform;
            inside.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
            Fill(inside);
            inside.offsetMin = new Vector2(edge, edge);
            inside.offsetMax = new Vector2(-edge, -edge);

            if (arrow)
            {
                Size(box.gameObject, 40f, 40f);
                Arrow(box.transform, key[0], 22f).gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
                return;
            }

            Text name = Write(box.transform, "Name", Bold, 22, TextAnchor.MiddleCenter);
            name.text = key;
            LayoutElement size = Size(name.gameObject, -1f, 40f);
            size.minWidth = 16f;
        }

        private static Text Done(RectTransform footer)
        {
            RectTransform button = Box(footer, "Done", MenuPanel.Red).rectTransform;
            button.anchorMin = button.anchorMax = button.pivot = new Vector2(1f, 0.5f);
            button.anchoredPosition = new Vector2(-Side, 0f);
            button.sizeDelta = new Vector2(168f, 64f);
            Text text = Write(button, "Text", ExtraBold, 34, TextAnchor.MiddleCenter);
            text.text = "DONE";
            Fill(text.rectTransform);
            return text;
        }

        /// <summary>An arrow up and one down, side by side.</summary>
        private static RectTransform Arrows(Transform parent, string name)
        {
            RectTransform pair = Part(parent, name);
            Place(pair, 0f, 0f, 48f, 22f);
            Arrow(pair, 'u', 22f).anchoredPosition = new Vector2(-13f, 0f);
            Arrow(pair, 'd', 22f).anchoredPosition = new Vector2(13f, 0f);
            return pair;
        }

        private static RectTransform Arrow(Transform parent, char way, float size)
        {
            RawImage arrow = Picture(parent, "Arrow " + way, "Arrow.png");
            arrow.rectTransform.sizeDelta = new Vector2(size, size);
            arrow.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 90f * "uldr".IndexOf(way));
            return arrow.rectTransform;
        }

        /// <summary>A screen of the HUD's own canvas that darkens the Race behind it.</summary>
        private static RectTransform Overlay(Transform hud, string name) =>
            Fill(Box(hud, name, new Color(0.02f, 0.01f, 0.015f, 0.5f)).rectTransform);

        private static GameObject CreateCanvas(Transform parent, string name)
        {
            var canvas = new GameObject(name);
            canvas.transform.SetParent(parent, false);
            canvas.AddComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = canvas.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;
            return canvas;
        }

        private static RectTransform Part(Transform parent, string name)
        {
            var part = new GameObject(name, typeof(RectTransform));
            part.transform.SetParent(parent, false);
            return (RectTransform)part.transform;
        }

        private static Image Box(Transform parent, string name, Color color)
        {
            Image box = Part(parent, name).gameObject.AddComponent<Image>();
            box.color = color;
            box.raycastTarget = false;
            return box;
        }

        private static RawImage Picture(Transform parent, string name, string file)
        {
            RawImage picture = Part(parent, name).gameObject.AddComponent<RawImage>();
            picture.texture = LoadPicture(file);
            picture.raycastTarget = false;
            return picture;
        }

        private static Text Write(
            Transform parent, string name, Font font, int size, TextAnchor alignment, Color? color = null)
        {
            Text text = Part(parent, name).gameObject.AddComponent<Text>();
            text.font = font;
            text.fontSize = size;
            text.alignment = alignment;
            text.color = color ?? Color.white;
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            text.raycastTarget = false;
            return text;
        }

        /// <summary>Lets a text that is too wide for its place be written smaller, on a narrow screen.</summary>
        private static void Shrink(Text text, int least)
        {
            text.gameObject.AddComponent<ShrinkText>().Configure(text, least);
        }

        /// <summary>Sets the children side by side, each as wide as it needs and as high as the parent.</summary>
        private static void LineUp(GameObject parent, float spacing, int left, int right)
        {
            var line = parent.AddComponent<HorizontalLayoutGroup>();
            line.spacing = spacing;
            line.padding = new RectOffset(left, right, 0, 0);
            line.childAlignment = TextAnchor.MiddleLeft;
            line.childControlWidth = true;
            line.childControlHeight = true;
            line.childForceExpandWidth = false;
            line.childForceExpandHeight = false;
        }

        /// <summary>Asks a layout for a size. A width below zero leaves it to the text.</summary>
        private static LayoutElement Size(GameObject part, float width, float height)
        {
            var size = part.AddComponent<LayoutElement>();
            size.preferredWidth = width;
            size.minHeight = height;
            size.preferredHeight = height;
            return size;
        }

        private static RectTransform Fill(RectTransform part)
        {
            part.anchorMin = Vector2.zero;
            part.anchorMax = Vector2.one;
            part.offsetMin = Vector2.zero;
            part.offsetMax = Vector2.zero;
            return part;
        }

        /// <summary>Places a part from the top left corner of its parent.</summary>
        private static void Place(RectTransform part, float x, float y, float width, float height)
        {
            part.anchorMin = part.anchorMax = part.pivot = new Vector2(0f, 1f);
            part.anchoredPosition = new Vector2(x, -y);
            part.sizeDelta = new Vector2(width, height);
        }

        /// <summary>Places a part from the top of its parent, as wide as the parent but for the two edges.</summary>
        private static void Stretch(RectTransform part, float left, float y, float right, float height)
        {
            part.anchorMin = new Vector2(0f, 1f);
            part.anchorMax = Vector2.one;
            part.pivot = new Vector2(0.5f, 1f);
            part.offsetMin = new Vector2(left, -y - height);
            part.offsetMax = new Vector2(-right, -y);
        }

        private static string Sentence(string name) =>
            name.Substring(0, 1) + name.Substring(1).ToLowerInvariant();

        private static Font LoadFont(string weight) =>
            AssetDatabase.LoadAssetAtPath<Font>(FontFolder + weight + ".ttf") ??
            throw new IOException("Missing the menu font " + weight + ".");

        private static Texture2D LoadPicture(string file)
        {
            string path = Folder + file;
            var importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer == null)
            {
                throw new IOException("Missing the menu picture " + path);
            }

            if (!importer.alphaIsTransparency || importer.npotScale != TextureImporterNPOTScale.None)
            {
                importer.alphaIsTransparency = true;
                importer.npotScale = TextureImporterNPOTScale.None;
                importer.wrapMode = TextureWrapMode.Clamp;
                importer.textureCompression = TextureImporterCompression.Uncompressed;
                importer.SaveAndReimport();
            }

            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }
    }
}
