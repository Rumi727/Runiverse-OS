#nullable enable
#if UNITY_EDITOR
using RuniOS.Inputs;
using RuniOS.Services;
using System;
using System.Diagnostics;
using System.Threading;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

// ReSharper disable All

public sealed partial class RhythmClockTestWindow : IPreciseInputHandler
{
    IDisposable? input;

    /// <summary>
    /// 입력을 받지 못하는 이유이며, 문제가 없으면 null입니다.
    /// </summary>
    string? inputError;

    // Written only by the input thread.
    volatile Key lastKey;
    volatile bool lastKeyPressed;
    volatile float mouseX;
    volatile float mouseY;
    volatile float pointerX;
    volatile float pointerY;
    volatile float scrollX;
    volatile float scrollY;
    long lastInputDelay;

    void StartInput()
    {
        inputError = null;

        try
        {
            input = ServiceRegistry.Get<IPreciseInputService>()?.Listen(this);
            if (input == null)
                inputError = "사용할 수 있는 정밀 입력 서비스가 없습니다.";
        }
        catch (InvalidOperationException e)
        {
            inputError = e.Message;
        }
    }

    void StopInput()
    {
        input?.Dispose();
        input = null;
    }

    void IPreciseInputHandler.OnKeyDown(Key key, long timestamp)
    {
        RecordDelay(timestamp);
        lastKey = key;
        lastKeyPressed = true;

        if (acceptingKeys && key is (Key.D or Key.F or Key.J or Key.K or Key.Space))
            Hit(timestamp);
    }

    void IPreciseInputHandler.OnKeyUp(Key key, long timestamp)
    {
        RecordDelay(timestamp);
        lastKey = key;
        lastKeyPressed = false;
    }

    void IPreciseInputHandler.OnMouseDown(MouseButton button, long timestamp)
    {
        RecordDelay(timestamp);

        if (acceptingButtons && button is (MouseButton.Left or MouseButton.Right))
            Hit(timestamp);
    }

    void IPreciseInputHandler.OnMouseMove(Vector2 delta, long timestamp)
    {
        RecordDelay(timestamp);
        mouseX += delta.x;
        mouseY += delta.y;
    }

    void IPreciseInputHandler.OnPointerMove(Vector2 position, long timestamp)
    {
        RecordDelay(timestamp);
        pointerX = position.x;
        pointerY = position.y;
    }

    void IPreciseInputHandler.OnMouseScroll(Vector2 delta, long timestamp)
    {
        RecordDelay(timestamp);
        scrollX += delta.x;
        scrollY += delta.y;
    }

    void RecordDelay(long timestamp) => Volatile.Write(ref lastInputDelay, Stopwatch.GetTimestamp() - timestamp);

    void UpdateInputStatus()
    {
        if (inputStatus == null)
            return;

        inputStatus.text =
            $"key\t\t\t{lastKey} {(lastKeyPressed ? "누름" : "뗌")}\n" +
            $"mouse delta sum\t{mouseX:0.000}, {mouseY:0.000}\n" +
            $"pointer position\t{pointerX:0.000}, {pointerY:0.000}\n" +
            $"scroll sum\t\t{scrollX:0}, {scrollY:0}\n" +
            $"input delay\t\t{Volatile.Read(ref lastInputDelay) * 1000d / Stopwatch.Frequency:0.00}ms";
    }
}
#endif
