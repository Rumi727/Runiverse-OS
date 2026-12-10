#nullable enable
using UnityEngine;
using UnityEngine.UIElements;

namespace RuniOS.UIElements
{
    /// <summary>
    /// The pointer manipulator of <see cref="UnclampedSlider"/>, modeled on Unity's internal <c>ClampedDragger</c> without page scrolling.<br/>
    /// Pressing invokes the click handler once, and moving the pointer after that invokes the drag handler.
    /// </summary>
    sealed class UnclampedSliderDragger : Clickable
    {
        // The same waits as Unity's ScrollWaitDefinitions, which ClampedDragger uses. Being repeatable makes Clickable invoke the click handler on press.
        const long firstWait = 250;
        const long regularWait = 30;

        /// <summary>
        /// Gets or sets whether the pointer is dragging freely. The click handler sets it after moving the dragger to the pointer.
        /// </summary>
        public bool isFree { get; set; }

        /// <summary>
        /// Gets where the pointer was pressed, in the local space of the target.
        /// </summary>
        public Vector2 startMousePosition { get; private set; }

        /// <summary>
        /// Gets how far the pointer moved since it was pressed.
        /// </summary>
        public Vector2 delta => lastMousePosition - startMousePosition;

        readonly Action dragHandler;

        public UnclampedSliderDragger(Action clickHandler, Action dragHandler) : base(clickHandler, firstWait, regularWait) => this.dragHandler = dragHandler;

        protected override void ProcessDownEvent(EventBase evt, Vector2 localPosition, int pointerId)
        {
            startMousePosition = localPosition;
            isFree = false;
            base.ProcessDownEvent(evt, localPosition, pointerId);

            dragHandler();
        }

        protected override void ProcessMoveEvent(EventBase evt, Vector2 localPosition)
        {
            base.ProcessMoveEvent(evt, localPosition);

            isFree = true;
            dragHandler();
        }
    }
}
