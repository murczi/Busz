#nullable enable
using System.Collections;
using System.Collections.Generic;
using Network;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.UI;

namespace UI
{
    public sealed class PyramidUI : MonoBehaviour
    {
        [Header("Wiring")]
        [SerializeField] private RectTransform container = null!;
        [SerializeField] private Image cardImagePrefab = null!;

        [Header("Sprites")]
        [SerializeField] private Sprite backSprite = null!;
        [SerializeField] private Sprite[] spritesInDeckOrder = new Sprite[52];

        [Header("Layout")]
        [SerializeField] private float horizontalSpacing = 10f;
        [SerializeField] private float verticalSpacing = 10f;

        [Header("Reveal")]
        [SerializeField] private float flipHalfDuration = 0.12f;
        [SerializeField] private float zoomDuration = 0.5f;
        [SerializeField] private float showDuration = 0.5f;

        private readonly List<Image> _slots = new();
        private int _levels;

        private void Start()
        {
            StartCoroutine(WaitAndBuild());
        }

        private IEnumerator WaitAndBuild()
        {
            GameState? gs = null;

            while (gs == null)
            {
                gs = FindAnyObjectByType<GameState>();
                yield return null;
            }

            while (gs.LayerCount.Value <= 0)
                yield return null;

            _levels = gs.LayerCount.Value;
            BuildPyramid(_levels);
        }

        public void BuildPyramid(int levels)
        {
            Clear();

            var rect = container.rect;
            var w = rect.width;
            var h = rect.height;

            var prefabRect = (RectTransform)cardImagePrefab.transform;
            var aspect = prefabRect.rect.height <= 0 || prefabRect.rect.width <= 0
                ? 1.4f
                : prefabRect.rect.height / prefabRect.rect.width;

            var widthLimited = (w - (levels - 1) * horizontalSpacing) / levels;
            var heightLimited = (h - (levels - 1) * verticalSpacing) / (levels * aspect);
            var cardW = Mathf.Min(widthLimited, heightLimited);
            var cardH = cardW * aspect;

            var pyramidH = levels * cardH + (levels - 1) * verticalSpacing;
            var y0 = -pyramidH / 2f + cardH / 2f;

            var revealIndex = 0;

            for (var row = 0; row < levels; row++)
            {
                var count = levels - row;
                var rowW = count * cardW + (count - 1) * horizontalSpacing;
                var x0 = -rowW / 2f + cardW / 2f;
                var y = y0 + row * (cardH + verticalSpacing);

                for (var col = 0; col < count; col++)
                {
                    var x = x0 + col * (cardW + horizontalSpacing);

                    var img = Instantiate(cardImagePrefab, container);
                    img.sprite = backSprite;
                    img.preserveAspect = true;

                    var rt = (RectTransform)img.transform;
                    rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
                    rt.pivot = new Vector2(0.5f, 0.5f);
                    rt.anchoredPosition = new Vector2(x, y);
                    rt.sizeDelta = new Vector2(cardW, cardH);
                    rt.localScale = Vector3.one;

                    _slots.Add(img);
                    revealIndex++;
                }
            }
        }

        public void Reveal(string cardName, int revealIndex)
        {
            if (revealIndex < 0 || revealIndex >= _slots.Count) return;

            var img = _slots[revealIndex];
            if (img == null) return;

            var front = ResolveSprite(cardName);
            StartCoroutine(BringToFront(img, front));
        }
        
        private IEnumerator BringToFront(Image img, Sprite? frontSprite)
        {
            var rt = img.rectTransform;

            img.transform.SetAsLastSibling();

            var startScale = rt.localScale;
            var targetScale = startScale * 2f;

            var startPos = rt.anchoredPosition3D;
            var targetPos = Vector3.zero;

            var elapsed = 0f;
            while (elapsed < zoomDuration)
            {
                elapsed += Time.deltaTime;
                var u = Mathf.Clamp01(elapsed / zoomDuration);

                rt.localScale = Vector3.Lerp(startScale, targetScale, u);
                rt.anchoredPosition3D = Vector3.Lerp(startPos, targetPos, u);

                yield return null;
            }

            rt.localScale = targetScale;
            rt.anchoredPosition3D = targetPos;

            yield return Flip(img, frontSprite, startPos);
        }

        private IEnumerator Flip(Image img, Sprite? frontSprite, Vector3 startPos)
        {

            var rt = img.rectTransform;

            var baseScale = rt.localScale;

            var t = 0f;
            while (t < flipHalfDuration)
            {
                t += Time.deltaTime;
                var k = Mathf.Clamp01(t / flipHalfDuration);

                rt.localScale = new Vector3(Mathf.Lerp(baseScale.x, 0f, k), baseScale.y, baseScale.z);
                yield return null;
            }

            if (frontSprite != null)
                img.sprite = frontSprite;

            t = 0f;
            while (t < flipHalfDuration)
            {
                t += Time.deltaTime;
                var k = Mathf.Clamp01(t / flipHalfDuration);

                rt.localScale = new Vector3(Mathf.Lerp(0f, baseScale.x, k), baseScale.y, baseScale.z);
                yield return null;
            }

            rt.localScale = baseScale;
            yield return SendToBack(img, startPos);
        }

        private IEnumerator SendToBack(Image img, Vector3 target)
        {
            yield return new WaitForSeconds(showDuration);
            var rt = img.rectTransform;

            var startScale = rt.localScale;
            var targetScale = startScale * .5f;

            var startPos = Vector3.zero;
            var targetPos = target;

            var elapsed = 0f;
            while (elapsed < zoomDuration)
            {
                elapsed += Time.deltaTime;
                var u = Mathf.Clamp01(elapsed / zoomDuration);

                rt.localScale = Vector3.Lerp(startScale, targetScale, u);
                rt.anchoredPosition3D = Vector3.Lerp(startPos, targetPos, u);

                yield return null;
            }

            rt.localScale = targetScale;
            rt.anchoredPosition3D = targetPos;
            
            GameState? gs = null;

            while (gs == null)
            {
                gs = FindAnyObjectByType<GameState>();
                yield return null;
            }
            
            gs.SubmitRevealDoneServerRpc();
        }
        
        private Sprite? ResolveSprite(string cardName)
        {
            if (spritesInDeckOrder == null || spritesInDeckOrder.Length == 0) return null;

            var idx = DeckOrderIndex(cardName);
            if (idx < 0) return null;

            var safe = idx % spritesInDeckOrder.Length;
            return spritesInDeckOrder[safe];
        }

        private static int DeckOrderIndex(string cardName)
        {
            if (string.IsNullOrWhiteSpace(cardName)) return -1;

            var suitChar = cardName[^1];
            var suitIndex = suitChar switch
            {
                'H' => 0,
                'D' => 1,
                'C' => 2,
                'S' => 3,
                _ => -1
            };
            if (suitIndex < 0) return -1;

            var rank = RankOf(cardName);
            var rankIndex = rank switch
            {
                "A" => 0,
                "2" => 1,
                "3" => 2,
                "4" => 3,
                "5" => 4,
                "6" => 5,
                "7" => 6,
                "8" => 7,
                "9" => 8,
                "10" => 9,
                "J" => 10,
                "Q" => 11,
                "K" => 12,
                _ => -1
            };
            if (rankIndex < 0) return -1;

            return suitIndex * 13 + rankIndex;
        }

        private static string RankOf(string cardName)
        {
            if (string.IsNullOrEmpty(cardName)) return "";
            return cardName.Length >= 3 ? cardName[..^1] : cardName[..1];
        }

        private void Clear()
        {
            for (var i = 0; i < _slots.Count; i++)
            {
                if (_slots[i] != null) Destroy(_slots[i].gameObject);
            }
            _slots.Clear();
        }
    }
}
