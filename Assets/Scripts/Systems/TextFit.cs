using UnityEngine;
using UnityEngine.UI;

namespace Abyss
{
    // 번역한 글이 글자 상자(RectTransform)에 들어가는 가장 큰 글자 크기를 구한다.
    // UITextLocalizer가 번역할 때마다 쓰고, 에디터 검사 도구(Localization Fit Check)도 같은 계산을 쓴다.
    //  - 줄바꿈(Wrap) 글: 상자 너비로 줄을 나눈 뒤 높이가 상자 안에 들어가야 한다
    //  - 한 줄(Overflow) 글: 너비와 높이가 상자 안에 들어가야 한다
    //  - 영어 원문이 이미 상자보다 큰 글(일부러 상자 밖까지 그리는 라벨)은 영어가 차지하던 크기까지 허용한다
    public static class TextFit
    {
        private static readonly TextGenerator generator = new();

        // fullSize부터 한 칸씩 줄여서 들어가는 크기를 돌려준다. minSize에서도 넘치면 minSize를 돌려주고 fits = false
        public static int FindSize(Text text, string shown, string english, int fullSize, int minSize, out bool fits)
        {
            Vector2 box = text.rectTransform.rect.size;
            fits = true;
            if (string.IsNullOrEmpty(shown) || box.x <= 0f) return fullSize;

            Vector2 budget = box;
            if (!string.IsNullOrEmpty(english))
                budget = Vector2.Max(box, Measure(text, english, fullSize, box.x));

            for (int size = fullSize; size >= minSize; size--)
            {
                if (Fits(text, shown, size, box.x, budget)) return size;
            }

            fits = false;
            return Mathf.Min(fullSize, minSize);
        }

        public static bool Fits(Text text, string value, int size, float boxWidth, Vector2 budget)
        {
            Vector2 needed = Measure(text, value, size, boxWidth);
            bool wrap = text.horizontalOverflow == HorizontalWrapMode.Wrap;
            bool widthOk = wrap || needed.x <= budget.x + 0.5f;
            return widthOk && needed.y <= budget.y + 0.5f;
        }

        // 글자 크기 size로 그렸을 때 필요한 너비·높이 (UI 단위)
        public static Vector2 Measure(Text text, string value, int size, float boxWidth)
        {
            bool wrap = text.horizontalOverflow == HorizontalWrapMode.Wrap;
            TextGenerationSettings settings = text.GetGenerationSettings(new Vector2(wrap ? boxWidth : 0f, 0f));
            settings.fontSize = size;
            settings.scaleFactor = 1f;
            settings.resizeTextForBestFit = false;
            settings.verticalOverflow = VerticalWrapMode.Overflow;

            settings.horizontalOverflow = HorizontalWrapMode.Overflow;
            float width = generator.GetPreferredWidth(value, settings);

            settings.horizontalOverflow = text.horizontalOverflow;
            float height = generator.GetPreferredHeight(value, settings);
            return new Vector2(width, height);
        }
    }
}
