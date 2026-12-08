using UnityEngine;

// マップ範囲の外側を雲で覆う。
// 空の GameObject に付けると、雲の平面を自動生成する。
// CloudBorder.shader が Assets 内にあること (Shader.Find で拾う)。
public class CloudBorder : MonoBehaviour
{
    [Header("マップ範囲 (ワールド座標)")]
    public Vector2 mapMin = new Vector2(-223.8f, -227.5f);
    public Vector2 mapMax = new Vector2(223.8f, 209.3f);

    [Header("雲")]
    public float height = 7f;          // 陸地の最高点 (約9.8) より少し低く、縁では上に見える高さ
    public float planeSize = 1100f;    // 雲平面の一辺
    public float fadeWidth = 28f;      // 縁から雲が濃くなるまでの幅
    public float density = 0.85f;
    public Color cloudColor = new Color(0.92f, 0.94f, 0.97f, 1f);

    void Start()
    {
        var shader = Shader.Find("Custom/CloudBorder");
        if (shader == null)
        {
            Debug.LogWarning("CloudBorder.shader が見つからない。Assets に入っているか確認して。");
            return;
        }

        var plane = GameObject.CreatePrimitive(PrimitiveType.Plane);
        plane.name = "CloudBorder";
        plane.transform.SetParent(transform, false);
        plane.transform.localScale = new Vector3(planeSize / 10f, 1f, planeSize / 10f);
        plane.transform.localPosition = new Vector3(
            (mapMin.x + mapMax.x) / 2f, height, (mapMin.y + mapMax.y) / 2f);
        Destroy(plane.GetComponent<Collider>());

        var mat = new Material(shader);
        mat.SetColor("_CloudColor", cloudColor);
        mat.SetVector("_MapMin", new Vector4(mapMin.x, mapMin.y, 0f, 0f));
        mat.SetVector("_MapMax", new Vector4(mapMax.x, mapMax.y, 0f, 0f));
        mat.SetFloat("_FadeWidth", fadeWidth);
        mat.SetFloat("_Density", density);

        var renderer = plane.GetComponent<MeshRenderer>();
        renderer.sharedMaterial = mat;
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        renderer.receiveShadows = false;
    }
}
