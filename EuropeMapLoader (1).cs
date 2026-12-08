// 欧州マップ読み込み試作 (2026-12-06)
// generate_europe_mesh.py が出力した europe_mesh.json を読み、
// 陸地メッシュ + 海面 + 試作港マーカーを生成する。
//
// 使い方:
//   1. europe_mesh.json を Assets のどこかに置く (TextAsset として割り当てる)
//   2. EuropeMapLoader.cs とシェーダ2つ (EuropeVertexColor.shader /
//      EuropeVertexColorURP.shader) を Assets に入れる。
//      Built-in / URP のどちらでも頂点カラーが出るよう自動で使い分ける
//   3. 空の GameObject に EuropeMapLoader を付け、meshJson に json を割り当てる
//   4. Play。カメラは (0, 340, -180) あたりから原点を見ると全体が入る
//
// 注意: この環境に C# コンパイラが無いため Unity でのコンパイルは未確認。
//       エラーが出たら Console の内容を送ってもらえれば直す。

using System;
using UnityEngine;

public class EuropeMapLoader : MonoBehaviour
{
    [Tooltip("generate_europe_mesh.py が出力した europe_mesh.json")]
    public TextAsset meshJson;

    [Tooltip("陸地用マテリアル。空なら Custom/EuropeVertexColor シェーダを探す")]
    public Material landMaterial;

    public Color seaColor = new Color(0.16f, 0.29f, 0.42f);

    // 試作港 (名前, 緯度, 経度)。実座標を入れれば自動で正しい場所に置ける
    static readonly (string name, float lat, float lon)[] SamplePorts =
    {
        ("リスボン",           38.72f,  -9.14f),
        ("ボルドー",           44.84f,  -0.58f),
        ("ロンドン",           51.51f,  -0.13f),
        ("ハンブルク",         53.55f,   9.99f),
        ("ヴェネツィア",       45.44f,  12.32f),
        ("コンスタンティノープル", 41.01f, 28.98f),
    };

    [Serializable]
    class MeshData
    {
        public Meta meta;
        public float[] vertices;   // x,y,z の繰り返し
        public float[] colors;     // r,g,b の繰り返し
        public int[] triangles;
    }

    [Serializable]
    class Meta
    {
        public float[] bbox;
        public float lon0;
        public float lat0;
        public float worldPerDegree;
        public float heightExaggeration;
    }

    MeshData data;

    void Start()
    {
        if (meshJson == null)
        {
            Debug.LogError("EuropeMapLoader: meshJson が未割り当て");
            return;
        }
        data = JsonUtility.FromJson<MeshData>(meshJson.text);
        BuildLand();
        BuildSea();
        BuildPorts();
        Debug.Log($"欧州マップ生成: 頂点 {data.vertices.Length / 3}, " +
                  $"三角形 {data.triangles.Length / 3}");
    }

    void BuildLand()
    {
        int vertexCount = data.vertices.Length / 3;
        var vertices = new Vector3[vertexCount];
        var colors = new Color[vertexCount];
        for (int i = 0; i < vertexCount; i++)
        {
            vertices[i] = new Vector3(
                data.vertices[i * 3], data.vertices[i * 3 + 1], data.vertices[i * 3 + 2]);
            colors[i] = new Color(
                data.colors[i * 3], data.colors[i * 3 + 1], data.colors[i * 3 + 2]);
        }

        var mesh = new Mesh
        {
            name = "EuropeLand",
            indexFormat = UnityEngine.Rendering.IndexFormat.UInt32,
            vertices = vertices,
            colors = colors,
            triangles = data.triangles,
        };
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();

        var go = new GameObject("EuropeLand");
        go.transform.SetParent(transform, false);
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        var renderer = go.AddComponent<MeshRenderer>();
        renderer.sharedMaterial = landMaterial != null ? landMaterial : DefaultLandMaterial();
    }

    Material DefaultLandMaterial()
    {
        // URP では Built-in 向けサーフェスシェーダがマゼンタになるため、
        // パイプラインに合う方を選ぶ
        bool isUrp = UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline != null;
        var shader = Shader.Find(isUrp
            ? "Custom/EuropeVertexColorURP"
            : "Custom/EuropeVertexColor");
        if (shader == null)
        {
            // 頂点カラーは出ないが形は見える。shader ファイルを入れると色が付く
            Debug.LogWarning("頂点カラー用シェーダが見つからない。" +
                             "EuropeVertexColor.shader と EuropeVertexColorURP.shader " +
                             "の両方を Assets に入れてほしい");
            shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
        }
        return new Material(shader);
    }

    void BuildSea()
    {
        var sea = GameObject.CreatePrimitive(PrimitiveType.Plane);
        sea.name = "Sea";
        sea.transform.SetParent(transform, false);
        // 海面は陸地メッシュの範囲ちょうどに合わせる (外側にはみ出さない)
        float minX = float.MaxValue, maxX = float.MinValue;
        float minZ = float.MaxValue, maxZ = float.MinValue;
        for (int i = 0; i < data.vertices.Length; i += 3)
        {
            float x = data.vertices[i];
            float z = data.vertices[i + 2];
            if (x < minX) minX = x;
            if (x > maxX) maxX = x;
            if (z < minZ) minZ = z;
            if (z > maxZ) maxZ = z;
        }
        // Plane プリミティブは 10x10 ユニット
        sea.transform.localScale = new Vector3((maxX - minX) / 10f, 1f, (maxZ - minZ) / 10f);
        sea.transform.localPosition = new Vector3((minX + maxX) / 2f, -0.05f, (minZ + maxZ) / 2f);
        Destroy(sea.GetComponent<Collider>());
        var renderer = sea.GetComponent<MeshRenderer>();
        var shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
        var mat = new Material(shader);
        mat.color = seaColor;
        renderer.sharedMaterial = mat;
    }

    void BuildPorts()
    {
        foreach (var (name, lat, lon) in SamplePorts)
        {
            var marker = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            marker.name = "Port_" + name;
            marker.transform.SetParent(transform, false);
            marker.transform.localScale = Vector3.one * 2.5f;
            marker.transform.localPosition = LatLonToWorld(lat, lon) + Vector3.up * 1.5f;
            Destroy(marker.GetComponent<Collider>());
            var renderer = marker.GetComponent<MeshRenderer>();
            var shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            var mat = new Material(shader);
            mat.color = new Color(0.85f, 0.25f, 0.2f);
            renderer.sharedMaterial = mat;
        }
    }

    /// <summary>緯度経度 -> ワールド座標。generate_europe_mesh.py の project() と同じ変換。</summary>
    public Vector3 LatLonToWorld(float lat, float lon)
    {
        float x = (lon - data.meta.lon0)
                  * Mathf.Cos(data.meta.lat0 * Mathf.Deg2Rad)
                  * data.meta.worldPerDegree;
        float z = (lat - data.meta.lat0) * data.meta.worldPerDegree;
        return new Vector3(x, 0f, z);
    }

    /// <summary>
    /// 2地点間の実距離 [km]。航行距離や近距離デバフの判定は
    /// メッシュ上の距離ではなくこちらを使う。
    /// </summary>
    public static float HaversineKm(float lat1, float lon1, float lat2, float lon2)
    {
        const float earthRadiusKm = 6371f;
        float dLat = (lat2 - lat1) * Mathf.Deg2Rad;
        float dLon = (lon2 - lon1) * Mathf.Deg2Rad;
        float a = Mathf.Sin(dLat / 2) * Mathf.Sin(dLat / 2)
                  + Mathf.Cos(lat1 * Mathf.Deg2Rad) * Mathf.Cos(lat2 * Mathf.Deg2Rad)
                  * Mathf.Sin(dLon / 2) * Mathf.Sin(dLon / 2);
        return earthRadiusKm * 2f * Mathf.Atan2(Mathf.Sqrt(a), Mathf.Sqrt(1f - a));
    }
}
