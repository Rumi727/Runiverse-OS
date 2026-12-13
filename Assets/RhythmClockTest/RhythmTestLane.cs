#nullable enable
#if UNITY_EDITOR
using RuniOS.Rhythm;
using RuniOS.Utility;
using UnityEngine;
using UnityEngine.UIElements;

// ReSharper disable All

/// <summary>
/// 1박자마다 판정선으로 내려오는 노트를 그리는 테스트용 요소입니다.
/// </summary>
public sealed class RhythmTestLane : VisualElement
{
    const float noteHeight = 10;
    const float judgementLineOffset = 80;
    const int maxNotes = 256;

    public RhythmTestLane()
    {
        focusable = true;
        style.backgroundColor = new Color(0.08f, 0.08f, 0.1f);
        style.overflow = Overflow.Hidden;

        hint = new Label
        {
            pickingMode = PickingMode.Ignore,
            style = { position = Position.Absolute, left = 0, right = 0, bottom = 20, color = Color.gray, unityTextAlign = TextAnchor.MiddleCenter }
        };
        Add(hint);

        // The keys are read by the input thread. Here they are only kept from reaching the editor.
        RegisterCallback<KeyDownEvent>(static x => x.StopPropagation());
        RegisterCallback<PointerEnterEvent>(_ => hovered = true);
        RegisterCallback<PointerLeaveEvent>(_ => hovered = false);
        generateVisualContent += Draw;
    }

    readonly Label hint;

    public bool acceptingKeys
    {
        get => _acceptingKeys;
        set
        {
            _acceptingKeys = value;
            hint.text = value ? "D F J K Space\n또는 여기서 마우스 왼쪽, 오른쪽 버튼" : "클릭하면 입력을 받습니다";
        }
    }
    bool _acceptingKeys;

    public bool hovered { get; private set; }

    public BPMMap? map { get; set; }
    public double time { get; set; }
    public float tempo { get; set; } = 1;
    public float scrollSpeed { get; set; }
    public double lastHitBeat { get; set; } = double.NegativeInfinity;

    void Draw(MeshGenerationContext context)
    {
        Painter2D painter = context.painter2D;
        Rect rect = contentRect;
        float lineY = rect.height - judgementLineOffset;

        FillRect(painter, new Rect(0, lineY - 1, rect.width, 2), acceptingKeys ? Color.white : Color.gray);

        if (map == null || tempo <= 0 || scrollSpeed <= 0)
            return;

        // Notes that pass the line keep falling to the bottom.
        double beat = map.TimeToBeat(time - ((judgementLineOffset / scrollSpeed) * tempo)).Ceil();
        for (int i = 0; i < maxNotes; i++, beat++)
        {
            float y = lineY - (float)(((map.BeatToTime(beat) - time) / tempo) * scrollSpeed);
            if (!(y > -noteHeight))
                break;

            bool measure = map.GetBeatInMeasure(beat) == 0;
            if (measure)
                FillRect(painter, new Rect(0, y - 0.5f, rect.width, 1), new Color(1, 1, 1, 0.25f));

            if (beat > lastHitBeat)
                FillRect(painter, new Rect(rect.width * 0.2f, y - (noteHeight / 2), rect.width * 0.6f, noteHeight), measure ? RhythmClockTestWindow.measureColor : RhythmClockTestWindow.beatColor);
        }
    }

    static void FillRect(Painter2D painter, Rect rect, Color color)
    {
        painter.fillColor = color;
        painter.BeginPath();
        painter.MoveTo(new Vector2(rect.xMin, rect.yMin));
        painter.LineTo(new Vector2(rect.xMax, rect.yMin));
        painter.LineTo(new Vector2(rect.xMax, rect.yMax));
        painter.LineTo(new Vector2(rect.xMin, rect.yMax));
        painter.ClosePath();
        painter.Fill();
    }
}
#endif
