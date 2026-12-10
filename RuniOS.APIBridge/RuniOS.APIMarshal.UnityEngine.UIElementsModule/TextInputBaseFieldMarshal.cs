#pragma warning disable CS1591 // 공개된 형식 또는 멤버에 대한 XML 주석이 없습니다.
using UnityEngine.UIElements;

namespace RuniOS.Editor.APIMarshal.UnityEngine.UIElements
{
    public abstract class TextInputBaseFieldMarshal<TValueType> : TextInputBaseField<TValueType> 
    {
        protected TextInputBaseFieldMarshal(int maxLength, char maskChar, TextInputBase textInputBase) : base(maxLength, maskChar, textInputBase) { }
        protected TextInputBaseFieldMarshal(string? label, int maxLength, char maskChar, TextInputBase textInputBase) : base(label, maxLength, maskChar, textInputBase) { }
        
        protected new TextInputBaseMarshal textInputBase => (TextInputBaseMarshal)base.textInputBase;

        // TextInputBase의 생성자가 internal이라 외부 어셈블리에서 상속할 수 없으므로, 생성자 접근만 중계합니다.
        protected abstract class TextInputBaseMarshal : TextInputBase { }
    }
}