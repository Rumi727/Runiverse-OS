#nullable enable
using RuniOS.Localizations;
using RuniOS.NBS;
using RuniOS.UIElements.Grids;
using UnityEngine.UIElements;

namespace RuniOS.UIElements.NBS
{
    /// <summary>
    /// Makes the content of the popup that <see cref="NBSNoteGridView"/> shows below the selected notes: everything the notes tell, from pitch, volume, and pan to the custom instrument and its sound file.<br/>
    /// <see cref="NBSNoteGridView"/>가 선택한 노트 아래에 표시하는 팝업의 내용을 만듭니다. 피치, 볼륨, 팬부터 커스텀 악기와 사운드 파일까지 노트가 가진 모든 정보입니다.
    /// </summary>
    public static class NBSNoteInfoPopup
    {
        public const string ussClassName = "runios-nbs-note-info";
        public const string rowUssClassName = ussClassName + "__row";
        public const string nameUssClassName = ussClassName + "__name";
        public const string valueUssClassName = ussClassName + "__value";

        // The values that a popup for several notes shows as a range, by their key in the language.
        static readonly string[] summaryKeys = ["tick", "layer", "key", "velocity", "panning", "pitch"];

        /// <summary>
        /// Makes the popup content for <paramref name="selection"/>, or <see langword="null"/> when it holds no note.<br/>
        /// <paramref name="selection"/>의 팝업 내용을 만들며, 노트가 없으면 <see langword="null"/>입니다.
        /// </summary>
        /// <param name="map">
        /// The map of the notes.<br/>
        /// 노트가 속한 맵입니다.
        /// </param>
        /// <param name="selection">
        /// The selection of the grid.<br/>
        /// 그리드의 선택입니다.
        /// </param>
        /// <param name="languageSource">
        /// The source of the language that the texts are shown in.<br/>
        /// 텍스트를 표시할 언어의 소스입니다.
        /// </param>
        public static VisualElement? Create(NBSMap map, GridSelection selection, LanguageSource languageSource)
        {
            string languageCode = languageSource.languageCode;

            // One pass over the selection finds the number of notes, the first note, and the range of every summarized value.
            int count = 0;
            NBSMapNote first = default;
            Span<int> minimums = stackalloc int[summaryKeys.Length];
            Span<int> maximums = stackalloc int[summaryKeys.Length];
            minimums.Fill(int.MaxValue);
            maximums.Fill(int.MinValue);

            foreach (GridItem item in selection)
            {
                if (item is not NBSNoteGridItem noteItem)
                    continue;

                if (count++ == 0)
                    first = noteItem.note;

                for (int i = 0; i < summaryKeys.Length; i++)
                {
                    int value = GetSummaryValue(noteItem.note, i);
                    minimums[i] = Math.Min(minimums[i], value);
                    maximums[i] = Math.Max(maximums[i], value);
                }
            }

            if (count == 0)
                return null;

            // PickingMode.Ignore does not apply to descendants, so every element of the popup sets it to let pointer input through to the grid.
            VisualElement content = new() { pickingMode = PickingMode.Ignore };
            content.AddToClassList(ussClassName);

            if (count == 1)
                AddNote(content, map, first, languageCode);
            else
            {
                AddRow(content, "notes", count.ToString(), languageCode);
                for (int i = 0; i < summaryKeys.Length; i++)
                    AddRow(content, summaryKeys[i], minimums[i] == maximums[i] ? minimums[i].ToString() : $"{minimums[i]} ~ {maximums[i]}", languageCode);
            }

            return content;
        }

        static int GetSummaryValue(in NBSMapNote mapNote, int index) => index switch
        {
            0 => mapNote.note.tick,
            1 => mapNote.note.layer + 1,
            2 => mapNote.note.key,
            3 => mapNote.note.velocity,
            4 => mapNote.note.panning - 100,
            _ => mapNote.note.pitch
        };

        static void AddNote(VisualElement content, NBSMap map, in NBSMapNote mapNote, string languageCode)
        {
            NBSNote note = mapNote.note;

            AddRow(content, "tick", note.tick.ToString(), languageCode);

            string layer = (note.layer + 1).ToString();
            if (map.TryGetLayer(note.layer, out NBSLayer row))
            {
                if (!string.IsNullOrEmpty(row.name))
                    layer += $" ({row.name})";

                if (row.lockState == NBSLayerLock.locked)
                    layer += $" · {GetText("locked", languageCode)}";
                else if (row.lockState == NBSLayerLock.solo)
                    layer += $" · {GetText("solo", languageCode)}";
            }

            AddRow(content, "layer", layer, languageCode);
            AddRow(content, "time", $"{TimeUtility.ToTimeString(mapNote.time)} ({mapNote.time:0.###} s)", languageCode);
            if (!double.IsPositiveInfinity(mapNote.nextStopTime))
                AddRow(content, "stop_time", $"{TimeUtility.ToTimeString(mapNote.nextStopTime)} ({mapNote.nextStopTime:0.###} s)", languageCode);

            AddRow(content, "source_index", mapNote.sourceIndex.ToString(), languageCode);

            if (map.TryGetCustomInstrumentIndex(note.instrument, out int customIndex))
            {
                NBSInstrument instrument = map.instruments[customIndex];
                AddRow(content, "instrument_custom", $"{note.instrument} ({instrument.name})", languageCode);
                AddRow(content, "sound_file", string.IsNullOrEmpty(instrument.soundFile) ? "-" : instrument.soundFile, languageCode);
                AddRow(content, "instrument_key", $"{NBSNoteBlockElement.GetKeyName(instrument.key)} ({instrument.key})", languageCode);
                AddRow(content, "press_key", instrument.pressKey ? "✓" : "✗", languageCode);

                if (instrument.function != NBSInstrumentFunction.none)
                    AddRow(content, "function", instrument.function.ToString(), languageCode);
            }
            else if (note.instrument < NBSInstrument.vanillaCount)
                AddRow(content, "instrument", $"{note.instrument} ({GetText("built_in", languageCode)})", languageCode);
            else
                AddRow(content, "instrument", $"{note.instrument} ({GetText("missing", languageCode)})", languageCode);

            AddRow(content, "key", $"{NBSNoteBlockElement.GetKeyName(note.key)} ({note.key})", languageCode);
            AddRow(content, "velocity", note.velocity.ToString(), languageCode);
            AddRow(content, "panning", GetPanningString(note.panning, languageCode), languageCode);
            AddRow(content, "pitch", note.pitch.ToString(), languageCode);
        }

        // Note Block Studio stores the pan from 0 (left) to 200 (right), and 100 is the center.
        static string GetPanningString(int panning, string languageCode) => panning switch
        {
            100 => $"{GetText("center", languageCode)} (100)",
            < 100 => $"{GetText("left", languageCode)} {100 - panning} ({panning})",
            _ => $"{GetText("right", languageCode)} {panning - 100} ({panning})"
        };

        static string GetText(string key, string languageCode) => LocalizationUtility.GetTextOrKey($"runios-editor:inspector.nbs_player.note_info.{key}", languageCode);

        static void AddRow(VisualElement content, string key, string value, string languageCode)
        {
            VisualElement row = new() { pickingMode = PickingMode.Ignore };
            row.AddToClassList(rowUssClassName);

            Label name = new(GetText(key, languageCode)) { pickingMode = PickingMode.Ignore };
            name.AddToClassList(nameUssClassName);
            row.Add(name);

            Label valueLabel = new(value) { pickingMode = PickingMode.Ignore };
            valueLabel.AddToClassList(valueUssClassName);
            row.Add(valueLabel);

            content.Add(row);
        }
    }
}
