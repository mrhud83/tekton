// The light and the mist's numbers (tools/lookdev/grade.py WEATHER and mist.py MIST), set as shader globals.
// Light is display-linear: Unity's lambert has no 1/pi, so the light's intensity is the sun strength / pi.
using UnityEngine;

public static class TektonWeather
{
    const float CloudTile = 900f, CloudHeight = 420f;
    static Texture2D gaps;
    static Color S(int r, int g, int b) => new Color(r / 255f, g / 255f, b / 255f).linear;

    /// camAt/camLook: the first camera, which the charged sun and the cloud's gap are placed for. sunPlan: the
    /// plan direction (east, north) the light travels in the clear and mist weathers.
    public static void Apply(string weather, Light sun, Vector3 camAt, Vector3 camLook, Vector2 sunPlan)
    {
        float strength = 4.252f, elevation = 46f, exposure = 1f, knee = 0.8f, cover = -1;
        Vector3 sunCol = new Vector3(1f, 0.882f, 0.833f), tint = new Vector3(0.931f, 0.763f, 0.631f);
        Color hor = S(186, 195, 216), zen = S(104, 144, 206), ground = S(150, 135, 115);
        Vector3 mistCol = new Vector3(0.60f, 0.645f, 0.665f), glow = new Vector3(0.98f, 0.80f, 0.60f), glowP = new Vector3(5f, 0.55f, 0f);
        Vector3 sea = new Vector3(1 / 170f, 34f, 170f), drift = new Vector3(1 / 38f, 2.6f, 24f); float air = 1 / 3800f, clear = 5f;
        Vector2 travel = sunPlan.normalized; bool mist = weather != "clear";
        if (weather == "mist")
        {
            strength = 2.5f; sunCol = new Vector3(1f, 0.86f, 0.72f); hor = S(205, 211, 214); zen = S(142, 165, 188); tint = new Vector3(0.92f, 0.90f, 0.86f);
        }
        else if (weather == "charged")
        {
            strength = 6.4f; sunCol = new Vector3(1f, 0.72f, 0.43f); elevation = 19f; hor = S(176, 186, 180); zen = S(74, 98, 116);
            tint = new Vector3(0.80f, 0.98f, 1.02f); exposure = 1.05f; knee = 0.72f; cover = 0.62f;
            mistCol = new Vector3(0.30f, 0.375f, 0.385f); glow = new Vector3(1f, 0.70f, 0.40f); glowP = new Vector3(3f, 1.15f, 0.32f);
            air = 1 / 4200f; sea = new Vector3(1 / 120f, 26f, 240f); drift = new Vector3(1 / 24f, 2f, 18f); clear = 7f;
            // the sun stands 58 degrees to the right of the first camera's view
            var v = camLook - camAt; float ang = Mathf.Atan2(v.z, v.x) - 58f * Mathf.Deg2Rad; travel = new Vector2(-Mathf.Cos(ang), -Mathf.Sin(ang));
        }
        float el = elevation * Mathf.Deg2Rad;
        var dir = new Vector3(travel.x * Mathf.Cos(el), -Mathf.Sin(el), travel.y * Mathf.Cos(el)).normalized;
        if (sun != null)
        {
            sun.transform.rotation = Quaternion.LookRotation(dir); sun.useColorTemperature = false;
            sun.color = new Color(sunCol.x, sunCol.y, sunCol.z).gamma; sun.intensity = strength / Mathf.PI;
            sun.shadowStrength = 1f; sun.shadowBias = 0.04f; sun.shadowNormalBias = 0.5f;
        }
        Shader.SetGlobalVector("_TekSkyHor", hor); Shader.SetGlobalVector("_TekSkyZen", zen); Shader.SetGlobalVector("_TekSkyGround", ground);
        Shader.SetGlobalVector("_TekAmbTint", tint); Shader.SetGlobalVector("_TekHaze", new Vector3(0.447f, 0.502f, 0.665f));
        Shader.SetGlobalVector("_TekMistCol", mistCol); Shader.SetGlobalVector("_TekGlow", glow); Shader.SetGlobalVector("_TekGlowP", glowP);
        Shader.SetGlobalVector("_TekSea", sea); Shader.SetGlobalVector("_TekDrift", drift);
        Shader.SetGlobalFloat("_TekAir", air); Shader.SetGlobalFloat("_TekClear", clear); Shader.SetGlobalFloat("_TekMistOn", mist ? 1 : 0);
        Shader.SetGlobalFloat("_TekExposure", exposure); Shader.SetGlobalFloat("_TekKnee", knee);
        Shader.SetGlobalFloat("_TekClouds", cover >= 0 ? 1 : 0); Shader.SetGlobalFloat("_TekGapOn", cover >= 0 ? 1 : 0);
        if (cover >= 0)
        {
            if (gaps == null) gaps = CloudGaps(cover, 3, 512);
            // shift the cloud so a wide gap lights the middle ground of the first camera
            var want = camAt + (camLook - camAt).normalized * 17f; want.y = 0;
            var px = gaps.GetPixelData<float>(0); int n = gaps.width; float best = -1e9f; int bi = 0, bj = 0;
            for (int j = 0; j < n; j += 8) for (int i = 0; i < n; i += 8)
                {
                    float near = Box(px, n, i, j, 9), wide = Box(px, n, i, j, 40), s = near - 0.8f * wide;
                    if (s > best) { best = s; bi = i; bj = j; }
                }
            var toSun = -dir; float t = CloudHeight / toSun.y;
            var shift = new Vector2(want.x + toSun.x * t - (bi + 0.5f) / n * CloudTile, want.z + toSun.z * t - (bj + 0.5f) / n * CloudTile);
            Shader.SetGlobalTexture("_TekGaps", gaps); Shader.SetGlobalVector("_TekGapShift", new Vector4(shift.x, shift.y, CloudTile, CloudHeight));
        }
    }

    static float Box(Unity.Collections.NativeArray<float> px, int n, int ci, int cj, int r)
    {
        float s = 0; int c = 0; int st = Mathf.Max(1, r / 4);
        for (int j = -r; j <= r; j += st) for (int i = -r; i <= r; i += st) { s += px[((cj + j) % n + n) % n * n + ((ci + i) % n + n) % n]; c++; }
        return s / c;
    }

    /// A tiling map of how much sun comes through the cloud: soft-edged gaps, 0 shade to 1 full sun. mist.py
    /// filters white noise to a k^-1.75 spectrum over 2..60 waves per tile; this sums tiling value noise with the
    /// same spectrum, then the same quantile cut and soft edge. Same statistics, not the same picture.
    public static Texture2D CloudGaps(float cover, int seed, int n)
    {
        var g = new float[n * n]; var rng = new System.Random(seed);
        for (int f = 2; f < 60; f = f < 8 ? f + 1 : (int)(f * 1.4f))
        {
            var lat = new float[f * f]; for (int k = 0; k < lat.Length; k++) lat[k] = (float)rng.NextDouble() * 2 - 1;
            float amp = Mathf.Pow(f, -0.75f);   // amplitude per octave band for a k^-1.75 spectrum in 2D
            for (int y = 0; y < n; y++) for (int x = 0; x < n; x++)
                {
                    float u = (float)x / n * f, v = (float)y / n * f; int i = (int)u, j = (int)v; float a = u - i, b = v - j; a = a * a * (3 - 2 * a); b = b * b * (3 - 2 * b);
                    int i1 = (i + 1) % f, j1 = (j + 1) % f;
                    g[y * n + x] += amp * Mathf.Lerp(Mathf.Lerp(lat[j * f + i], lat[j * f + i1], a), Mathf.Lerp(lat[j1 * f + i], lat[j1 * f + i1], a), b);
                }
        }
        var sorted = (float[])g.Clone(); System.Array.Sort(sorted); float q = sorted[(int)(cover * (sorted.Length - 1))];
        double mean = 0, var = 0; foreach (var x in g) mean += x; mean /= g.Length; foreach (var x in g) var += (x - mean) * (x - mean);
        float w = (float)System.Math.Sqrt(var / g.Length) * 0.32f;
        for (int k = 0; k < g.Length; k++) { float t = Mathf.Clamp01((g[k] - q + w) / (2 * w)); g[k] = t * t * (3 - 2 * t); }
        var tex = new Texture2D(n, n, TextureFormat.RFloat, false, true) { name = "TektonCloudGaps", wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Bilinear };
        tex.SetPixelData(g, 0); tex.Apply(false, false);
        return tex;
    }
}
