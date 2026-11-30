using UnityEngine;
using UnityEngine.UIElements;

namespace Orion.LetsOpenA.UI
{
    /// Aspect-ratio aware UI for every game in the series (bar task Z6, made shared): call Apply() every frame
    /// (it only does work when the screen changes shape) and the panel fits any window, phone or tablet.
    ///
    /// Landscape screens use a 1366x800 layout, scaled by whichever side is the tighter fit: narrower than 16:10
    /// (a 4:3 tablet, say) fits the width so nothing runs off the side; wider (16:9, 21:9, a phone on its side) fits
    /// the height so nothing runs off the bottom. Portrait screens (a tablet held upright) switch to an 800x1366
    /// layout fitted to the width. The root gets "ar-tall" in portrait and "ar-wide" past 2.2:1, so each game's
    /// stylesheet can rearrange its panels; phones get a size boost, and large text a bit more on top.
    public sealed class AspectFit
    {
        readonly UIDocument _doc;
        readonly VisualElement _root;
        int _w, _h;
        bool _largeText;

        public bool Tall { get; private set; }
        public bool Wide { get; private set; }

        public AspectFit(UIDocument doc, VisualElement root, bool largeText = false)
        {
            _doc = doc; _root = root; _largeText = largeText;
            var ps = doc.panelSettings;
            ps.scaleMode = PanelScaleMode.ScaleWithScreenSize;
            ps.screenMatchMode = PanelScreenMatchMode.MatchWidthOrHeight;
            Apply();
        }

        public bool LargeText
        {
            get => _largeText;
            set { _largeText = value; _doc.panelSettings.scale = UiKit.UiScale(value, Tall); }
        }

        /// Refits the panel if the screen has changed shape since last time. True if it did.
        public bool Apply()
        {
            int w = Screen.width, h = Screen.height;
            if (w == _w && h == _h) return false;
            _w = w; _h = h;
            float a = h > 0 ? (float)w / h : 1.7f;
            Tall = a < 1f;
            Wide = a > 2.2f;
            var ps = _doc.panelSettings;
            ps.referenceResolution = Tall ? new Vector2Int(800, 1366) : new Vector2Int(1366, 800);
            ps.match = Tall || a < 1366f / 800f ? 0f : 1f;
            ps.scale = UiKit.UiScale(_largeText, Tall);
            _root.EnableInClassList("ar-tall", Tall);
            _root.EnableInClassList("ar-wide", Wide);
            return true;
        }
    }
}
