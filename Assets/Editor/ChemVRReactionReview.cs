#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using ChemistryLab.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace ChemistryLab.EditorTools
{
    [InitializeOnLoad]
    public static class ChemVRReactionReview
    {
        private const string Pending = "ChemVR.ReactionReview.Pending";
        private const string WithAudio = "ChemVR.ReactionReview.WithAudio";
        private static int stage;
        private static double next;
        private static double deadline;
        private static Camera camera;
        private static LiquidContainer vessel;
        private static ParticleSystem emitter;
        private static AudioSource mentorSource;
        private static bool playbackFinished;
        private static int firstAudioSample;
        private static string Output => Path.GetFullPath("outputs/reaction-review");

        static ChemVRReactionReview()
        {
            EditorApplication.playModeStateChanged += OnPlayMode;
        }

        public static void Run() => Begin(false);

        public static void RunWithMentorPlayback() => Begin(true);

        private static void Begin(bool withAudio)
        {
            if (!Application.isBatchMode || SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null)
                throw new InvalidOperationException("Run in batch mode with graphics, without -quit.");
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            SessionState.SetBool(Pending, true);
            SessionState.SetBool(WithAudio, withAudio);
            EditorApplication.EnterPlaymode();
        }

        private static void OnPlayMode(PlayModeStateChange state)
        {
            if (!SessionState.GetBool(Pending, false)) return;
            if (state == PlayModeStateChange.EnteredPlayMode)
            {
                stage = 0;
                next = EditorApplication.timeSinceStartup + 0.5;
                deadline = next + 50;
                EditorApplication.update += Tick;
            }
            else if (state == PlayModeStateChange.EnteredEditMode)
            {
                Finish(1, "Exited Play mode before completing the review.");
            }
        }

        private static void Tick()
        {
            double now = EditorApplication.timeSinceStartup;
            if (now < next) return;
            try
            {
                Require(now < deadline, "Reaction review timed out.");
                switch (stage++)
                {
                    case 0:
                        Directory.CreateDirectory(Output);
                        Require(Resources.LoadAll<VFX.ReactionVfxProfile>("ChemVR/VFX/Profiles").Length == 8,
                            "Missing runtime VFX profiles.");
                        Setup();
                        next = now + 0.35;
                        break;
                    case 1:
                        ResetLiquid(LiquidType.SodiumCarbonate, new Color(0.82f, 0.90f, 0.94f, 0.30f));
                        Frame("gas-before");
                        vessel.AddLiquid(LiquidType.HydrochloricAcid, 35f, new Color(0.86f, 0.94f, 1f, 0.26f));
                        next = now + 1.2;
                        break;
                    case 2:
                        Verify("carbon_dioxide", "Reaction Reaction Gas Bubbles", "gas-active");
                        ResetLiquid(LiquidType.CopperSulfate, new Color(0.23f, 0.70f, 0.88f, 0.44f));
                        Frame("sediment-before");
                        vessel.AddLiquid(LiquidType.SodiumHydroxide, 35f, new Color(0.86f, 0.94f, 1f, 0.26f));
                        next = now + 1.2;
                        break;
                    case 3:
                        Verify("precipitation", "Reaction Precipitate Settling", "sediment-active");
                        ResetLiquid(LiquidType.SodiumHydroxide, new Color(0.92f, 0.96f, 1f, 0.25f));
                        Frame("indicator-before");
                        vessel.AddLiquid(LiquidType.Phenolphthalein, 5f, Color.clear);
                        next = now + 0.65;
                        break;
                    case 4:
                        VerifySurface("color_change", "indicator-mixing", false);
                        next = now + 1.2;
                        break;
                    case 5:
                        Frame("indicator-after");
                        vessel.AddLiquid(LiquidType.HydrochloricAcid, 30f, Color.clear);
                        next = now + 0.65;
                        break;
                    case 6:
                        VerifySurface("neutralization", "neutralization-mixing", false);
                        ResetLiquid(LiquidType.Water, new Color(0.86f, 0.94f, 1f, 0.26f));
                        vessel.temperature = 25f;
                        Frame("heat-before");
                        vessel.AddLiquid(LiquidType.ConcentratedSulfuricAcid, 35f, Color.clear);
                        next = now + 0.65;
                        break;
                    case 7:
                        VerifySurface("acid_dilution", "heat-active", true);
                        Require(Mathf.Abs(vessel.temperature - 55f) < 0.001f,
                            "Legacy visual changed the simulated temperature a second time.");
                        Require(!GameObject.Find("Reaction Thermal Reaction Bubbles"), "Heating alone emitted bubbles.");
                        ResetLiquid(LiquidType.HydrogenPeroxide, new Color(0.82f, 0.90f, 0.94f, 0.30f));
                        vessel.AddLiquid(LiquidType.ManganeseDioxide, 35f, Color.clear);
                        next = now + 1.2;
                        break;
                    case 8:
                        Verify("hydrogen_peroxide", "Reaction Oxygen Bubble Column", "catalyst-active");
                        ResetLiquid(LiquidType.Water, new Color(0.82f, 0.90f, 0.94f, 0.30f));
                        Vector3 surface = VesselSurface();
                        var anchor = new GameObject("Fixture Surface Marker").transform;
                        anchor.position = surface - Vector3.up * 0.028f;
                        emitter = ReactionVisualDirector.PlayTroughBubbles(anchor, 2.2f, 22f);
                        next = now + 1;
                        break;
                    case 9:
                        VerifyEmitterFrame(emitter, "trough-active");
                        ReactionVisualDirector.PlayContainedVapor(vessel, VesselSurface() + Vector3.up * 0.004f, 3f, 0.7f);
                        next = now + 1.3;
                        break;
                    case 10:
                        VerifyEmitterFrame(FindEmitter("Reaction Contained Vapor Plume"), "contained-vapor-active");
                        vessel.gameObject.SetActive(false);
                        ReactionVisualDirector.PlayFlameTest("钠样品", vessel.transform.position + Vector3.up * 0.12f);
                        next = now + 0.8;
                        break;
                    case 11:
                        Require(ReactionVisualDirector.GetTelemetry().reactionId == "flame_test", "Missing flame telemetry.");
                        VerifyEmitterFrame(FindEmitter("Reaction Flame Core"), "flame-active");
                        if (!SessionState.GetBool(WithAudio, false))
                        {
                            Finish(0, "PASS: gas, sediment, indicator, neutralization, heat, catalyst and three apparatus cues.");
                            return;
                        }
                        if (Object.FindObjectsOfType<AudioListener>().Length == 0) camera.gameObject.AddComponent<AudioListener>();
                        var speaker = Audio.TTSSpeaker.EnsureInstance();
                        mentorSource = speaker.GetComponent<AudioSource>();
                        playbackFinished = false;
                        firstAudioSample = -1;
                        speaker.SpeakRemote("气泡正在上升。", () => playbackFinished = true);
                        next = now + 0.1;
                        break;
                    case 12:
                        Require(!playbackFinished, "TTS finished without a playing AudioSource.");
                        if (mentorSource.isPlaying && mentorSource.clip != null && mentorSource.timeSamples > 0)
                        {
                            firstAudioSample = mentorSource.timeSamples;
                            next = now + 0.18;
                        }
                        else
                        {
                            stage--;
                            next = now + 0.05;
                        }
                        break;
                    case 13:
                        Require(mentorSource.isPlaying && mentorSource.timeSamples > firstAudioSample,
                            "Unity playback clock did not advance.");
                        Debug.Log($"[ChemVR][ReactionReview] Mentor audio: {mentorSource.clip.frequency} Hz; sample position {firstAudioSample} -> {mentorSource.timeSamples}.");
                        Finish(0, "PASS: expanded visual review and Unity mentor audio playback.");
                        break;
                }
            }
            catch (Exception ex)
            {
                Finish(1, ex.ToString());
            }
        }

        private static void Setup()
        {
            const int layer = 30;
            Vector3 origin = new Vector3(12f, 3f, 12f);
            camera = new GameObject("Reaction Review Camera").AddComponent<Camera>();
            camera.enabled = false;
            camera.stereoTargetEye = StereoTargetEyeMask.None;
            camera.cullingMask = 1 << layer;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.055f, 0.082f, 0.085f);
            camera.allowHDR = false;
            camera.nearClipPlane = 0.015f;
            camera.fieldOfView = 34f;
            Vector3 eye = origin + new Vector3(0.30f, 0.34f, -0.60f);
            camera.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(origin + Vector3.up * 0.12f - eye));
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.63f, 0.70f, 0.70f);
            var lamp = new GameObject("Review Key").AddComponent<Light>();
            lamp.type = LightType.Directional;
            lamp.cullingMask = 1 << layer;
            lamp.transform.rotation = Quaternion.Euler(45f, -30f, 0);
            lamp.intensity = 1.0f;

            var root = new GameObject("Reaction Review Vessel") { layer = layer };
            root.transform.position = origin;
            vessel = root.AddComponent<LiquidContainer>();
            root.AddComponent<Chemistry.AcidDilutionEffect>();
            vessel.minLiquidY = -0.025f;
            vessel.maxLiquidY = 0.025f;
            var glass = Primitive(PrimitiveType.Cylinder, root.transform, "Vessel Glass",
                new Vector3(0, 0.125f, 0), new Vector3(0.23f, 0.125f, 0.23f), layer);
            var glassMaterial = new Material(Shader.Find("ChemVR/Glass"));
            glassMaterial.color = new Color(0.84f, 0.94f, 1f, 0.14f);
            glassMaterial.renderQueue = 3003;
            glass.sharedMaterial = glassMaterial;
            var liquid = Primitive(PrimitiveType.Cylinder, root.transform, "Liquid",
                new Vector3(0, 0.083f, 0), new Vector3(0.216f, 0.10f, 0.216f), layer);
            liquid.sharedMaterial = new Material(Shader.Find("ChemVR/Liquid"));
            vessel.liquidRenderer = liquid;
            vessel.liquidMeshTransform = liquid.transform;
            vessel.EnsureLiquidVisuals();
            var plinth = Primitive(PrimitiveType.Cube, root.transform, "Review Surface",
                new Vector3(0, -0.022f, 0), new Vector3(2, 0.040f, 1f), layer);
            plinth.sharedMaterial = new Material(Shader.Find("Standard")) { color = new Color(0.24f, 0.33f, 0.34f) };
        }

        private static MeshRenderer Primitive(PrimitiveType type, Transform parent, string name,
            Vector3 localPosition, Vector3 localScale, int layer)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.layer = layer;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPosition;
            go.transform.localScale = localScale;
            go.GetComponent<Collider>().enabled = false;
            return go.GetComponent<MeshRenderer>();
        }

        private static void ResetLiquid(LiquidType type, Color tint)
        {
            vessel.RemoveLiquid(vessel.volume);
            vessel.AddLiquid(type, 300f, tint);
        }

        private static Vector3 VesselSurface()
        {
            Bounds b = vessel.liquidRenderer.bounds;
            return new Vector3(b.center.x, b.max.y, b.center.z);
        }

        private static ParticleSystem FindEmitter(string name) => GameObject.Find(name)?.GetComponent<ParticleSystem>();

        private static void Verify(string id, string emitterName, string frameName)
        {
            Require(ReactionVisualDirector.GetTelemetry().reactionId == id, "Wrong reaction: " + id);
            Require(Mathf.Abs(vessel.volume - 335f) < 0.001f, "Unexpected simulated fill.");
            var emitter = FindEmitter(emitterName);
            Require(emitter != null && emitter.particleCount > 3, "Emitter missing or empty: " + emitterName);
            Bounds bounds = vessel.liquidRenderer.bounds;
            var particles = new ParticleSystem.Particle[emitter.particleCount];
            int count = emitter.GetParticles(particles);
            float meanTravel = 0f;
            for (int i = 0; i < count; i++)
            {
                var p = particles[i].position;
                Require(p.y >= bounds.min.y - 0.024f && p.y <= bounds.max.y + 0.025f,
                    "Particle escaped the liquid.");
                meanTravel += p.y - emitter.transform.position.y;
            }
            Require(id == "precipitation" ? meanTravel < -0.01f : meanTravel > 0.01f,
                "Particle motion is not aligned with the reaction.");
            VerifyEmitterFrame(emitter, frameName);
        }

        private static void VerifyEmitterFrame(ParticleSystem emitter, string frameName)
        {
            Require(emitter != null && emitter.particleCount > 3, "Missing live emitter: " + frameName);
            var renderer = emitter.GetComponent<ParticleSystemRenderer>();
            emitter.gameObject.layer = vessel.gameObject.layer;
            renderer.enabled = false;
            Color32[] withoutEffect = Frame(null);
            renderer.enabled = true;
            Color32[] after = Frame(frameName);
            int changed = ChangedPixels(withoutEffect, after, 12);
            Require(changed > 30 && changed < after.Length * 0.20, "Unexpected rendered change: " + changed);
            Debug.Log($"[ChemVR][ReactionReview] {frameName}: particles={emitter.particleCount}, changedPixels={changed}, volume={vessel.volume}.");
        }

        private static void VerifySurface(string id, string frameName, bool pulse)
        {
            Require(ReactionVisualDirector.GetTelemetry().reactionId == id, "Wrong reaction: " + id);
            var material = vessel.liquidRenderer.material;
            Color32[] active = Frame(frameName);
            if (pulse)
            {
                Vector4 state = material.GetVector("_SurfacePulse");
                Require(state.y > 0.1f, "Missing live surface disturbance.");
                material.SetVector("_SurfacePulse", Vector4.zero);
            }
            else
            {
                float progress = material.GetFloat("_MixProgress");
                Require(progress > 0.05f && progress < 0.95f, "Did not capture during mixing.");
                material.SetFloat("_MixProgress", 1f);
            }
            int changed = ChangedPixels(Frame(null), active, pulse ? 5 : 12);
            Require(changed > 50, "No rendered surface effect: " + id + ", changed=" + changed);
            Debug.Log($"[ChemVR][ReactionReview] {id}: surface changedPixels={changed}.");
        }

        private static int ChangedPixels(Color32[] first, Color32[] second, int threshold) =>
            second.Where((pixel, i) =>
                Math.Abs(pixel.r - first[i].r) + Math.Abs(pixel.g - first[i].g) +
                Math.Abs(pixel.b - first[i].b) > threshold).Count();

        private static Color32[] Frame(string name)
        {
            var target = RenderTexture.GetTemporary(1080, 720, 24, RenderTextureFormat.ARGB32);
            var frame = new Texture2D(1080, 720, TextureFormat.RGB24, false);
            RenderTexture previous = RenderTexture.active;
            try
            {
                camera.targetTexture = target;
                camera.Render();
                RenderTexture.active = target;
                frame.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0);
                frame.Apply();
                if (name != null)
                    File.WriteAllBytes(Path.Combine(Output, name + ".png"), frame.EncodeToPNG());
                return frame.GetPixels32();
            }
            finally
            {
                camera.targetTexture = null;
                RenderTexture.active = previous;
                RenderTexture.ReleaseTemporary(target);
                Object.Destroy(frame);
            }
        }

        private static void Require(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException(message);
        }

        private static void Finish(int code, string message)
        {
            SessionState.SetBool(Pending, false);
            SessionState.SetBool(WithAudio, false);
            EditorApplication.update -= Tick;
            if (code == 0) Debug.Log("[ChemVR][ReactionReview] " + message);
            else Debug.LogError("[ChemVR][ReactionReview] " + message);
            EditorApplication.Exit(code);
        }
    }
}
#endif
