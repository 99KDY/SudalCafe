using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

public sealed partial class CCafeTheme
{
    // Keep each original illustration, including its exact iconography and visible footprint.
    // Coordinates are from the unmodified sprite (normalized, with y measured from the top).
    private readonly struct LocalePaperFrame
    {
        public readonly Rect Mask, Label;
        public readonly float SampleY;
        public readonly bool Transparent;
        public LocalePaperFrame(float mx0, float my0, float mx1, float my1,
            float lx0, float ly0, float lx1, float ly1, float sampleY, bool transparent = false)
        {
            Mask = Rect.MinMaxRect(mx0, my0, mx1, my1);
            Label = Rect.MinMaxRect(lx0, ly0, lx1, ly1);
            SampleY = sampleY;
            Transparent = transparent;
        }
    }

    private static readonly Dictionary<string, LocalePaperFrame> _localePaperFrames = new()
    {
        ["Start"] = new LocalePaperFrame(0.300f, 0.320f, 0.700f, 0.680f, 0.220f, 0.280f, 0.740f, 0.790f, 0.700f),
        ["Settings"] = new LocalePaperFrame(0.510f, 0.320f, 0.780f, 0.650f, 0.340f, 0.240f, 0.900f, 0.770f, 0.690f),
        ["GearLabel"] = new LocalePaperFrame(0.490f, 0.320f, 0.800f, 0.650f, 0.350f, 0.240f, 0.900f, 0.770f, 0.690f),
        ["Slot1"] = new LocalePaperFrame(0.320f, 0.270f, 0.840f, 0.680f, 0.285f, 0.220f, 0.900f, 0.780f, 0.710f),
        ["Slot2"] = new LocalePaperFrame(0.320f, 0.270f, 0.840f, 0.680f, 0.285f, 0.220f, 0.900f, 0.780f, 0.710f),
        ["Slot3"] = new LocalePaperFrame(0.320f, 0.270f, 0.840f, 0.680f, 0.285f, 0.220f, 0.900f, 0.780f, 0.710f),
        ["Shop"] = new LocalePaperFrame(0.350f, 0.380f, 0.870f, 0.680f, 0.300f, 0.290f, 0.900f, 0.770f, 0.695f),
        ["Arrange"] = new LocalePaperFrame(0.350f, 0.380f, 0.870f, 0.680f, 0.300f, 0.290f, 0.900f, 0.770f, 0.695f),
        ["Book"] = new LocalePaperFrame(0.350f, 0.380f, 0.870f, 0.680f, 0.290f, 0.280f, 0.900f, 0.770f, 0.695f),
        ["FriendBook"] = new LocalePaperFrame(0.350f, 0.380f, 0.870f, 0.680f, 0.290f, 0.280f, 0.900f, 0.770f, 0.695f),
        ["StampBook"] = new LocalePaperFrame(0.350f, 0.380f, 0.870f, 0.680f, 0.290f, 0.280f, 0.900f, 0.770f, 0.695f),
        ["RecipeBtn"] = new LocalePaperFrame(0.390f, 0.310f, 0.880f, 0.690f, 0.310f, 0.200f, 0.900f, 0.780f, 0.270f),
        ["FriendBookBtn"] = new LocalePaperFrame(0.390f, 0.310f, 0.880f, 0.690f, 0.310f, 0.200f, 0.900f, 0.780f, 0.270f),
        ["StampBookBtn"] = new LocalePaperFrame(0.390f, 0.310f, 0.880f, 0.690f, 0.310f, 0.200f, 0.900f, 0.780f, 0.270f),
        ["OpenCafe"] = new LocalePaperFrame(0.300f, 0.320f, 0.700f, 0.690f, 0.230f, 0.260f, 0.740f, 0.790f, 0.710f),
        ["OpenCafeTouch"] = new LocalePaperFrame(0.300f, 0.320f, 0.700f, 0.690f, 0.230f, 0.260f, 0.740f, 0.790f, 0.710f),
        ["StartBrewing"] = new LocalePaperFrame(0.300f, 0.320f, 0.700f, 0.690f, 0.230f, 0.260f, 0.740f, 0.790f, 0.710f),
        ["StartBrewingTouch"] = new LocalePaperFrame(0.300f, 0.320f, 0.700f, 0.690f, 0.230f, 0.260f, 0.740f, 0.790f, 0.710f),
        ["Speak"] = new LocalePaperFrame(0.300f, 0.320f, 0.700f, 0.690f, 0.230f, 0.260f, 0.740f, 0.790f, 0.710f),
        ["BrowseCafe"] = new LocalePaperFrame(0.330f, 0.320f, 0.820f, 0.680f, 0.260f, 0.240f, 0.920f, 0.780f, 0.720f),
        ["BrowseCafeTouch"] = new LocalePaperFrame(0.330f, 0.320f, 0.820f, 0.680f, 0.260f, 0.240f, 0.920f, 0.780f, 0.720f),
        ["ReturnToHall"] = new LocalePaperFrame(0.330f, 0.320f, 0.820f, 0.680f, 0.260f, 0.240f, 0.920f, 0.780f, 0.720f),
        ["ReturnToHallTouch"] = new LocalePaperFrame(0.330f, 0.320f, 0.820f, 0.680f, 0.260f, 0.240f, 0.920f, 0.780f, 0.720f),
        ["Upgrades"] = new LocalePaperFrame(0.350f, 0.300f, 0.850f, 0.680f, 0.300f, 0.220f, 0.900f, 0.780f, 0.250f),
        ["Machines"] = new LocalePaperFrame(0.350f, 0.300f, 0.840f, 0.680f, 0.300f, 0.220f, 0.900f, 0.780f, 0.250f),
        ["OpenMusic"] = new LocalePaperFrame(0.450f, 0.300f, 0.780f, 0.680f, 0.430f, 0.210f, 0.910f, 0.790f, 0.250f),
        ["ApplyMenu"] = new LocalePaperFrame(0.440f, 0.300f, 0.720f, 0.670f, 0.440f, 0.210f, 0.910f, 0.790f, 0.250f),
        ["ConfirmYes"] = new LocalePaperFrame(0.410f, 0.300f, 0.740f, 0.670f, 0.410f, 0.210f, 0.910f, 0.790f, 0.250f),
        ["PlaceItem"] = new LocalePaperFrame(0.470f, 0.310f, 0.690f, 0.680f, 0.470f, 0.210f, 0.900f, 0.790f, 0.250f),
        ["ChooseSpot"] = new LocalePaperFrame(0.340f, 0.290f, 0.820f, 0.700f, 0.340f, 0.200f, 0.920f, 0.800f, 0.250f),
        ["ToPlace"] = new LocalePaperFrame(0.410f, 0.300f, 0.760f, 0.680f, 0.400f, 0.210f, 0.920f, 0.790f, 0.250f),
        ["ToShop"] = new LocalePaperFrame(0.410f, 0.300f, 0.760f, 0.680f, 0.400f, 0.210f, 0.920f, 0.790f, 0.250f),
        ["DrawerButton"] = new LocalePaperFrame(0.300f, 0.610f, 0.700f, 0.870f, 0.120f, 0.570f, 0.880f, 0.850f, 0.560f),
        ["DrawerTop"] = new LocalePaperFrame(0.380f, 0.270f, 0.760f, 0.700f, 0.360f, 0.230f, 0.950f, 0.770f, 0.500f, true),
        ["BoriName"] = new LocalePaperFrame(0.450f, 0.250f, 0.730f, 0.640f, 0.360f, 0.200f, 0.920f, 0.800f, 0.710f),
        ["SodamName"] = new LocalePaperFrame(0.450f, 0.250f, 0.730f, 0.640f, 0.360f, 0.200f, 0.920f, 0.800f, 0.710f),
        ["GuideLeft"] = new LocalePaperFrame(0.130f, 0.680f, 0.870f, 0.880f, 0.100f, 0.650f, 0.900f, 0.890f, 0.640f),
        ["GuideRight"] = new LocalePaperFrame(0.130f, 0.680f, 0.870f, 0.880f, 0.100f, 0.650f, 0.900f, 0.890f, 0.640f),
        ["Intro"] = new LocalePaperFrame(0.150f, 0.250f, 0.860f, 0.700f, 0.080f, 0.200f, 0.920f, 0.800f, 0.220f),
        ["AdvanceLine"] = new LocalePaperFrame(0.310f, 0.300f, 0.760f, 0.690f, 0.100f, 0.210f, 0.790f, 0.780f, 0.250f),
        ["EndLine"] = new LocalePaperFrame(0.310f, 0.300f, 0.760f, 0.690f, 0.100f, 0.210f, 0.790f, 0.780f, 0.250f),
        ["BackItem"] = new LocalePaperFrame(0.390f, 0.290f, 0.820f, 0.690f, 0.340f, 0.200f, 0.910f, 0.790f, 0.250f),
        ["InventoryBack"] = new LocalePaperFrame(0.390f, 0.290f, 0.820f, 0.690f, 0.340f, 0.200f, 0.910f, 0.790f, 0.250f),
        ["TabDaily"] = new LocalePaperFrame(0.420f, 0.260f, 0.700f, 0.560f, 0.420f, 0.220f, 0.700f, 0.570f, 0.580f),
        ["TabInventory"] = new LocalePaperFrame(0.420f, 0.260f, 0.700f, 0.560f, 0.420f, 0.220f, 0.700f, 0.570f, 0.580f),
        ["TabRecipes"] = new LocalePaperFrame(0.420f, 0.260f, 0.700f, 0.560f, 0.420f, 0.220f, 0.700f, 0.570f, 0.580f),
        ["TabRecord"] = new LocalePaperFrame(0.420f, 0.260f, 0.700f, 0.560f, 0.420f, 0.220f, 0.700f, 0.570f, 0.580f),
        ["TabSave"] = new LocalePaperFrame(0.420f, 0.260f, 0.700f, 0.560f, 0.420f, 0.220f, 0.700f, 0.570f, 0.580f),
        ["TabStore"] = new LocalePaperFrame(0.420f, 0.260f, 0.700f, 0.560f, 0.420f, 0.220f, 0.700f, 0.570f, 0.580f),
        ["TabStory"] = new LocalePaperFrame(0.420f, 0.260f, 0.700f, 0.560f, 0.420f, 0.220f, 0.700f, 0.570f, 0.580f),
        ["TabUnlock"] = new LocalePaperFrame(0.420f, 0.260f, 0.700f, 0.560f, 0.420f, 0.220f, 0.700f, 0.570f, 0.580f),
        ["TabUp"] = new LocalePaperFrame(0.375f, 0.285f, 0.690f, 0.570f, 0.350f, 0.220f, 0.735f, 0.570f, 0.580f),
        ["Detail0"] = new LocalePaperFrame(0.420f, 0.260f, 0.700f, 0.560f, 0.420f, 0.220f, 0.700f, 0.570f, 0.580f),
        ["Detail1"] = new LocalePaperFrame(0.420f, 0.260f, 0.700f, 0.560f, 0.420f, 0.220f, 0.700f, 0.570f, 0.580f),
        ["Detail2"] = new LocalePaperFrame(0.420f, 0.260f, 0.700f, 0.560f, 0.420f, 0.220f, 0.700f, 0.570f, 0.580f),
        ["Detail3"] = new LocalePaperFrame(0.420f, 0.260f, 0.700f, 0.560f, 0.420f, 0.220f, 0.700f, 0.570f, 0.580f),
        ["Detail4"] = new LocalePaperFrame(0.420f, 0.260f, 0.700f, 0.560f, 0.420f, 0.220f, 0.700f, 0.570f, 0.580f),
        ["Detail5"] = new LocalePaperFrame(0.420f, 0.260f, 0.700f, 0.560f, 0.420f, 0.220f, 0.700f, 0.570f, 0.580f),
        ["Detail6"] = new LocalePaperFrame(0.420f, 0.260f, 0.700f, 0.560f, 0.420f, 0.220f, 0.700f, 0.570f, 0.580f),
        ["Detail7"] = new LocalePaperFrame(0.420f, 0.260f, 0.700f, 0.560f, 0.420f, 0.220f, 0.700f, 0.570f, 0.580f),
        ["Detail8"] = new LocalePaperFrame(0.420f, 0.260f, 0.700f, 0.560f, 0.420f, 0.220f, 0.700f, 0.570f, 0.580f),
        ["Erase1"] = new LocalePaperFrame(0.280f, 0.280f, 0.770f, 0.600f, 0.280f, 0.200f, 0.820f, 0.620f, 0.630f),
        ["Erase2"] = new LocalePaperFrame(0.280f, 0.280f, 0.770f, 0.600f, 0.280f, 0.200f, 0.820f, 0.620f, 0.630f),
        ["Erase3"] = new LocalePaperFrame(0.280f, 0.280f, 0.770f, 0.600f, 0.280f, 0.200f, 0.820f, 0.620f, 0.630f),
        ["OpenConfirmation"] = new LocalePaperFrame(0.360f, 0.140f, 0.700f, 0.250f, 0.320f, 0.105f, 0.750f, 0.255f, 0.265f),
        ["TraySlot"] = new LocalePaperFrame(0.310f, 0.590f, 0.730f, 0.870f, 0.120f, 0.550f, 0.880f, 0.880f, 0.550f),
        ["CupSpace"] = new LocalePaperFrame(0.310f, 0.590f, 0.730f, 0.870f, 0.120f, 0.550f, 0.880f, 0.880f, 0.550f),
        ["EmptySnack"] = new LocalePaperFrame(0.100f, 0.590f, 0.910f, 0.840f, 0.040f, 0.580f, 0.960f, 0.870f, 0.500f, true),
        ["CreamBase"] = new LocalePaperFrame(0.500f, 0.300f, 0.800f, 0.700f, 0.340f, 0.190f, 0.920f, 0.790f, 0.250f),
        ["CreamLit"] = new LocalePaperFrame(0.500f, 0.300f, 0.800f, 0.700f, 0.340f, 0.190f, 0.920f, 0.790f, 0.250f),
        ["ConfirmNo"] = new LocalePaperFrame(0.100f, 0.270f, 0.890f, 0.710f, 0.100f, 0.180f, 0.900f, 0.820f, 0.230f),
        ["EraseNo"] = new LocalePaperFrame(0.100f, 0.270f, 0.890f, 0.710f, 0.100f, 0.180f, 0.900f, 0.820f, 0.230f),
        ["EraseYes"] = new LocalePaperFrame(0.100f, 0.270f, 0.890f, 0.710f, 0.100f, 0.180f, 0.900f, 0.820f, 0.230f),
        ["MoveItem"] = new LocalePaperFrame(0.100f, 0.270f, 0.890f, 0.710f, 0.100f, 0.180f, 0.900f, 0.820f, 0.230f),
        ["NoMenu"] = new LocalePaperFrame(0.100f, 0.270f, 0.890f, 0.710f, 0.100f, 0.180f, 0.900f, 0.820f, 0.230f),
        ["Read"] = new LocalePaperFrame(0.100f, 0.270f, 0.890f, 0.710f, 0.100f, 0.180f, 0.900f, 0.820f, 0.230f),
        ["SaveAccept"] = new LocalePaperFrame(0.100f, 0.270f, 0.890f, 0.710f, 0.100f, 0.180f, 0.900f, 0.820f, 0.230f),
        ["SaveCancel"] = new LocalePaperFrame(0.100f, 0.270f, 0.890f, 0.710f, 0.100f, 0.180f, 0.900f, 0.820f, 0.230f),
        ["SaveDelete"] = new LocalePaperFrame(0.100f, 0.270f, 0.890f, 0.710f, 0.100f, 0.180f, 0.900f, 0.820f, 0.230f),
        ["StoreItem"] = new LocalePaperFrame(0.100f, 0.270f, 0.890f, 0.710f, 0.100f, 0.180f, 0.900f, 0.820f, 0.230f),
        ["TurnItem"] = new LocalePaperFrame(0.100f, 0.270f, 0.890f, 0.710f, 0.100f, 0.180f, 0.900f, 0.820f, 0.230f),
    };

    private static readonly Dictionary<string, Material> _localePaperMaterials = new();
    private static readonly Dictionary<Image, Material> _localePaperOriginals = new();
    private static Shader _localePaperShader;

    private static bool TryLocalePaperFrame(string art, out LocalePaperFrame frame)
    {
        if (_localePaperFrames.TryGetValue(art, out frame)) return true;
        if (art.StartsWith("Group") || art.StartsWith("Upgrade"))
        {
            frame = new LocalePaperFrame(.10f, .27f, .89f, .71f, .10f, .18f, .90f, .82f, .23f);
            return true;
        }
        return false;
    }

    // The English caption is longer, so move the existing icon inside the same
    // illustrated paper button rather than scaling the whole design or shrinking the label.
    private static bool TryLocaleIconShift(string art, out Rect region, out float shift)
    {
        switch (art)
        {
            case "Settings": region = Rect.MinMaxRect(.166f, .27f, .390f, .72f); shift = -.075f; return true;
            case "GearLabel": region = Rect.MinMaxRect(.240f, .27f, .480f, .72f); shift = -.125f; return true;
            case "CreamBase":
            case "CreamLit": region = Rect.MinMaxRect(.245f, .27f, .455f, .72f); shift = -.115f; return true;
            case "RecipeBtn":
            case "FriendBookBtn":
            case "StampBookBtn": region = Rect.MinMaxRect(.195f, .29f, .380f, .75f); shift = -.085f; return true;
            case "Book":
            case "FriendBook":
            case "StampBook": region = Rect.MinMaxRect(.110f, .31f, .295f, .75f); shift = -.026f; return true;
            case "Shop":
            case "Arrange": region = Rect.MinMaxRect(.104f, .31f, .320f, .76f); shift = -.023f; return true;
            case "Slot1":
            case "Slot2":
            case "Slot3": region = Rect.MinMaxRect(.175f, .25f, .306f, .73f); shift = -.055f; return true;
            default: region = default; shift = 0f; return false;
        }
    }

    private static Material LocalePaperMaterial(string art, out Rect label)
    {
        label = default;
        if (!TryLocalePaperFrame(art, out var frame)) return null;
        label = frame.Label;
        if (_localePaperMaterials.TryGetValue(art, out var existing) && existing != null) return existing;
        if (_localePaperShader == null) _localePaperShader = Resources.Load<Shader>("Shaders/LocalePaperMask");
        Sprite sprite = LoadSprite(art);
        if (_localePaperShader == null || !_localePaperShader.isSupported || sprite == null) return null;

        Rect bounds = sprite.rect;
        float left = bounds.x / sprite.texture.width;
        float bottom = bounds.y / sprite.texture.height;
        float width = bounds.width / sprite.texture.width;
        float height = bounds.height / sprite.texture.height;
        var m = frame.Mask;
        var material = new Material(_localePaperShader)
        {
            name = "Locale Paper " + art,
            hideFlags = HideFlags.HideAndDontSave
        };
        material.SetVector("_InkRegion", new Vector4(left + m.xMin * width, bottom + (1f - m.yMax) * height,
            left + m.xMax * width, bottom + (1f - m.yMin) * height));
        material.SetFloat("_PaperSampleY", bottom + (1f - frame.SampleY) * height);
        material.SetFloat("_TransparentInk", frame.Transparent ? 1f : 0f);
        if (TryLocaleIconShift(art, out Rect icon, out float shift))
        {
            material.SetVector("_IconRegion", new Vector4(left + icon.xMin * width, bottom + (1f - icon.yMax) * height,
                left + icon.xMax * width, bottom + (1f - icon.yMin) * height));
            material.SetFloat("_IconShiftX", shift * width);
            // Text repair and icon repair use separate clean paper rows; sampling
            // through the bottom of an icon otherwise produces a vertical streak.
            material.SetFloat("_IconPaperSampleY", bottom + (1f - Mathf.Max(.18f, icon.yMin - .035f)) * height);
        }
        _localePaperMaterials.Add(art, material);
        return material;
    }

    private static bool TrySetLocalePaper(Image image, string art, out Rect label)
    {
        Material material = LocalePaperMaterial(art, out label);
        if (material == null) return false;
        if (!_localePaperOriginals.ContainsKey(image)) _localePaperOriginals.Add(image, image.material);
        if (image.material != material) image.material = material;
        return true;
    }

    private static bool CanUseLocalePaper(string art) => LocalePaperMaterial(art, out _) != null;

    private static void RestoreLocalePaper(Image image)
    {
        if (!_localePaperOriginals.TryGetValue(image, out Material previous)) return;
        _localePaperOriginals.Remove(image);
        if (image != null) image.material = previous;
    }

    private static void ClearLocalePaper()
    {
        foreach (var pair in _localePaperOriginals)
            if (pair.Key != null) pair.Key.material = pair.Value;
        _localePaperOriginals.Clear();
        foreach (Material value in _localePaperMaterials.Values)
            if (value != null) Destroy(value);
        _localePaperMaterials.Clear();
        _localePaperShader = null;
    }
}
