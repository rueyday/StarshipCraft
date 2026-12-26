using UnityEngine;

// The view on the way into a world, out of it, or through a jump gate: the ship
// stays in shot the whole time while cloud (or the gate's tunnel) closes in
// behind it.
//
// The ship moves to its own layer and a second camera draws it over the main
// picture, with a sheet of cloud in between. By the time that sheet is solid
// nothing but the ship is on screen, and the scene behind can be swapped.
public class EntryView : MonoBehaviour
{
    public const int Layer = 31; // only ever used here (and by the speed streaks)

    Camera main, lens;
    Ship ship;
    Transform back, front;
    Material backMat, frontMat, cloudMat, warpMat;
    ParticleSystem plasma;
    Light glow;
    float flow;

    public static EntryView Create(Camera main)
    {
        var go = new GameObject("Entry view");
        go.transform.SetParent(main.transform, false);
        var v = go.AddComponent<EntryView>();
        v.main = main;
        v.lens = go.AddComponent<Camera>();
        v.lens.allowHDR = false;
        v.lens.clearFlags = CameraClearFlags.Depth;
        v.lens.cullingMask = 1 << Layer;
        v.lens.depth = main.depth + 1f;
        v.lens.nearClipPlane = 0.3f; // the front sheet hangs at 1.5 m
        v.lens.farClipPlane = 400f;
        v.back = v.Sheet("Cloud behind", 120f, 1000, 0f, out v.cloudMat);
        v.front = v.Sheet("Cloud in front", 1.5f, 4000, 1f, out v.frontMat);
        v.warpMat = new Material(Shader.Find("StarshipCraft/Warp")) { renderQueue = 1000 };
        v.warpMat.SetTexture("_Noise", WorldArt.CloudTex());
        v.warpMat.SetColor("_Deep", new Color(0.05f, 0.02f, 0.2f));
        v.warpMat.SetColor("_Bright", Gate.Tint);
        go.SetActive(false);
        return v;
    }

    Transform Sheet(string sheetName, float distance, int queue, float inFront, out Material mat)
    {
        var go = new GameObject(sheetName) { layer = Layer };
        go.transform.SetParent(transform, false);
        go.transform.localPosition = Vector3.forward * distance;
        var m = new Mesh { name = sheetName };
        m.vertices = new[] { new Vector3(-0.5f, -0.5f), new Vector3(-0.5f, 0.5f), new Vector3(0.5f, 0.5f), new Vector3(0.5f, -0.5f) };
        m.uv = new[] { Vector2.zero, Vector2.up, Vector2.one, Vector2.right };
        m.triangles = new[] { 0, 1, 2, 0, 2, 3 };
        go.AddComponent<MeshFilter>().sharedMesh = m;
        var r = go.AddComponent<MeshRenderer>();
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        r.receiveShadows = false;
        mat = new Material(Shader.Find("StarshipCraft/EntryCloud")) { renderQueue = queue };
        mat.SetTexture("_Noise", WorldArt.CloudTex());
        mat.SetFloat("_Front", inFront);
        r.sharedMaterial = mat;
        return go.transform;
    }

    // Through cloud of this colour; no colour means through a jump gate.
    public void Show(Ship who, Color? cloud)
    {
        Hide();
        ship = who;
        backMat = cloud != null ? cloudMat : warpMat;
        back.GetComponent<MeshRenderer>().sharedMaterial = backMat;
        front.gameObject.SetActive(cloud != null);
        if (cloud != null)
        {
            cloudMat.SetColor("_Color", cloud.Value);
            frontMat.SetColor("_Color", cloud.Value);
        }

        // Behind even the biggest hull, from as far back as the camera stands for it.
        back.localPosition = Vector3.forward * Mathf.Max(120f, 17f * ship.Scale + ship.Reach + 40f);
        Vector3 size = ship.HullSize;
        plasma = FX.EntryPlasma(ship.transform, size);
        glow = new GameObject("Entry glow").AddComponent<Light>();
        glow.transform.SetParent(ship.transform, false);
        glow.transform.localPosition = new Vector3(0f, -size.y * 0.5f - 2f, size.z * 0.5f + 2f);
        glow.color = cloud != null ? new Color(1f, 0.5f, 0.2f) : new Color(0.45f, 0.6f, 1f);
        glow.range = (cloud != null ? 14f : 24f) + size.z;
        glow.intensity = 0f;

        SetLayer(Layer);
        main.cullingMask &= ~(1 << Layer);
        gameObject.SetActive(true);
        Set(0f, 0f);
    }

    public void Hide()
    {
        if (plasma != null) Destroy(plasma.gameObject);
        if (glow != null) Destroy(glow.gameObject);
        if (ship != null) SetLayer(0);
        ship = null;
        if (main != null) main.cullingMask |= 1 << Layer;
        gameObject.SetActive(false);
    }

    void SetLayer(int layer)
    {
        foreach (var t in ship.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = layer;
    }

    // Once a frame, after the camera has moved. leaving: the scene has changed.
    public void Set(float veil, float heat, bool leaving = false)
    {
        if (ship == null) return;
        lens.fieldOfView = main.fieldOfView;
        flow += Time.deltaTime * 0.62f;
        Vector3 at = ship.transform.position;
        Vector3 aim = main.WorldToViewportPoint(at + ship.transform.forward * 400f);
        Vector3 hull = main.WorldToViewportPoint(at);
        var where = new Vector4(aim.x, aim.y, hull.x, hull.y);
        Fit(back, backMat, veil, flow, where);
        if (backMat == warpMat) warpMat.SetFloat("_Leaving", leaving ? 1f : 0f);
        Fit(front, frontMat, veil, flow * 1.8f, where);

        var em = plasma.emission;
        em.rateOverTime = heat * 420f;
        // In the tunnel it is the walls that light the hull, in passing waves.
        glow.intensity = backMat == warpMat ? veil * (2.2f + 1.6f * Mathf.Sin(flow * 24f))
            : heat * 3.2f * (0.85f + 0.15f * Mathf.Sin(Time.time * 41f));
    }

    void Fit(Transform sheet, Material mat, float veil, float distance, Vector4 where)
    {
        float tall = 2f * sheet.localPosition.z * Mathf.Tan(main.fieldOfView * 0.5f * Mathf.Deg2Rad) * 1.02f;
        sheet.localScale = new Vector3(tall * main.aspect, tall, 1f);
        mat.SetFloat("_Veil", veil);
        mat.SetFloat("_Flow", distance);
        mat.SetFloat("_Aspect", main.aspect);
        mat.SetVector("_Aim", where);
    }
}
