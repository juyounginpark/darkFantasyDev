using UnityEngine;
using UnityEditor;
using System.IO;

// GreenForest 머티리얼을 URP/Simple Lit 셰이더로 일괄 변환하는 에디터 도구.
// Unity 메뉴: Tools → GreenForest → Convert Materials to URP
public class ConvertGreenForestToURP
{
    [MenuItem("Tools/GreenForest/Convert Materials to URP")]
    static void Convert()
    {
        string folder = "Assets/GreenForest/Materials";
        string[] guids = AssetDatabase.FindAssets("t:Material", new[] { folder });

        if (guids.Length == 0)
        {
            EditorUtility.DisplayDialog("변환", "Assets/GreenForest/Materials 에서 머티리얼을 찾을 수 없습니다.", "확인");
            return;
        }

        Shader simpleLit = Shader.Find("Universal Render Pipeline/Simple Lit");
        if (simpleLit == null)
        {
            // Simple Lit 이 없으면 Lit 시도
            simpleLit = Shader.Find("Universal Render Pipeline/Lit");
        }
        if (simpleLit == null)
        {
            EditorUtility.DisplayDialog("변환 실패", "URP 셰이더를 찾을 수 없습니다. URP 패키지가 설치되어 있는지 확인하세요.", "확인");
            return;
        }

        int count = 0;
        foreach (string guid in guids)
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null) continue;

            // 이미 URP 셰이더면 건너뛰기
            if (mat.shader != null && mat.shader.name.Contains("Universal Render Pipeline"))
                continue;

            // 기존 텍스처/색상 보존
            Texture mainTex = mat.HasProperty("_MainTex") ? mat.GetTexture("_MainTex") : null;
            Color color = mat.HasProperty("_Color") ? mat.GetColor("_Color") : Color.white;
            float cutoff = mat.HasProperty("_Cutoff") ? mat.GetFloat("_Cutoff") : 0.5f;
            Texture bumpMap = mat.HasProperty("_BumpMap") ? mat.GetTexture("_BumpMap") : null;
            bool hadAlphaClip = mat.IsKeywordEnabled("_ALPHATEST_ON") || cutoff > 0.01f;

            // 셰이더 교체
            mat.shader = simpleLit;

            // 텍스처/색상 복원
            if (mainTex != null)
            {
                if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", mainTex);
                if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", mainTex);
            }
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", color);

            if (bumpMap != null && mat.HasProperty("_BumpMap"))
                mat.SetTexture("_BumpMap", bumpMap);

            // 나뭇잎 등 알파 클리핑이 필요한 머티리얼
            if (hadAlphaClip && mat.HasProperty("_AlphaClip"))
            {
                mat.SetFloat("_AlphaClip", 1f);
                mat.SetFloat("_Cutoff", cutoff);
                mat.EnableKeyword("_ALPHATEST_ON");
                mat.renderQueue = 2450; // AlphaTest
            }

            EditorUtility.SetDirty(mat);
            count++;
            Debug.Log($"[GreenForest→URP] 변환 완료: {path}");
        }

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        EditorUtility.DisplayDialog("변환 완료", $"{count}개 머티리얼을 URP/Simple Lit 으로 변환했습니다.", "확인");
    }
}
