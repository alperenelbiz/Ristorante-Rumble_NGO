using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace RistoranteRumble.Tests
{
    public class QualityLevelTests
    {
        private static readonly string[] COSTS =
        {
            "m_RenderScale", "m_MSAA", "m_MainLightShadowmapResolution", "m_ShadowDistance", "m_ShadowCascadeCount", "m_SoftShadowQuality"
        };

        // No shader of the game reads these, and no lamp casts shadows
        private static readonly string[] UNUSED =
        {
            "m_RequireDepthTexture", "m_RequireOpaqueTexture", "m_AdditionalLightShadowsSupported"
        };

        private static SerializedObject[] Pipelines()
        {
            var options = AssetDatabase.LoadAssetAtPath<GameOptionsSO>("Assets/Data/Settings/GameOptions.asset");
            return options.qualities.Select(quality => new SerializedObject(quality.pipeline)).ToArray();
        }

        [Test]
        public void EachQualityLevel_IsCheaperThanTheNext()
        {
            var pipelines = Pipelines();
            for (int i = 1; i < pipelines.Length; i++)
            {
                foreach (string cost in COSTS)
                    Assert.LessOrEqual(Number(pipelines[i - 1], cost), Number(pipelines[i], cost), $"{cost} of {Name(pipelines[i - 1])}");
                Assert.Less(Number(pipelines[i - 1], "m_RenderScale"), Number(pipelines[i], "m_RenderScale"));
            }
        }

        [Test]
        public void NoQualityLevel_PaysForUnusedFeatures()
        {
            foreach (var pipeline in Pipelines())
                foreach (string feature in UNUSED)
                    Assert.Zero(Number(pipeline, feature), $"{feature} of {Name(pipeline)}");
        }

        // A build leaves out what a switched off feature needs, but still starts the feature: the player shows nothing
        [Test]
        public void NoRenderer_HasASwitchedOffFeature()
        {
            foreach (var pipeline in Pipelines())
            {
                var renderers = pipeline.FindProperty("m_RendererDataList");
                for (int i = 0; i < renderers.arraySize; i++)
                {
                    var features = new SerializedObject(renderers.GetArrayElementAtIndex(i).objectReferenceValue).FindProperty("m_RendererFeatures");
                    for (int k = 0; k < features.arraySize; k++)
                    {
                        var feature = new SerializedObject(features.GetArrayElementAtIndex(k).objectReferenceValue);
                        Assert.NotZero(Number(feature, "m_Active"), $"{Name(feature)} of {Name(pipeline)}");
                    }
                }
            }
        }

        private static string Name(SerializedObject pipeline) => pipeline.targetObject.name;

        private static double Number(SerializedObject pipeline, string field)
        {
            var property = pipeline.FindProperty(field);
            return property.propertyType switch
            {
                SerializedPropertyType.Float => property.floatValue,
                SerializedPropertyType.Boolean => property.boolValue ? 1 : 0,
                _ => property.intValue
            };
        }
    }
}
