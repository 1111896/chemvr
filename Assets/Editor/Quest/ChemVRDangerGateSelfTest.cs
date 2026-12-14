#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Reflection;
using ChemistryLab.AI;
using ChemistryLab.Apparatus;
using ChemistryLab.Core;
using ChemistryLab.Interaction;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace ChemistryLab.EditorTools
{
    // These checks invoke real component methods in Edit mode. They do not
    // exercise the warning UI, Play-mode lifecycle, network, or headset input.
    public static class ChemVRDangerGateSelfTest
    {
        private const BindingFlags PrivateInstance = BindingFlags.Instance | BindingFlags.NonPublic;

        public static void SelfTest()
        {
            if (!Application.isBatchMode)
                throw new InvalidOperationException("Run this isolated check with -batchmode.");

            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            int failed = 0;
            var checks = new KeyValuePair<string, Action<Fixture>>[]
            {
                Check("unrelated_event_keeps_volumes", f =>
                {
                    f.Pending();
                    Invoke(f.Pour, "HandleDangerProceeded", new DangerWarningEvent());
                    f.ExpectVolumes(50f, 40f);
                    Require(!Get<bool>(f.Pour, "_dangerPourApproved"), "Unrelated event approved pour.");
                }),
                Check("confirmation_transfers_once", f =>
                {
                    var pending = f.Pending();
                    Invoke(f.Pour, "HandleDangerProceeded", pending);
                    f.ExpectVolumes(40f, 50f);
                    Invoke(f.Pour, "HandleDangerProceeded", pending);
                    f.ExpectVolumes(40f, 50f);
                    Require(Get<LiquidContainer>(f.Pour, "_pendingDangerTarget") == null, "Pending target retained.");
                }),
                Check("cancellation_keeps_volumes_and_requires_upright", f =>
                {
                    var pending = f.Pending();
                    Invoke(f.Pour, "HandleDangerCancelled", pending);
                    f.ExpectVolumes(50f, 40f);
                    Require(Get<bool>(f.Pour, "_requiresUprightReset"), "Cancellation did not require upright reset.");
                    Require(!Get<bool>(f.Pour, "_dangerPourApproved"), "Cancellation approved pour.");
                    Invoke(f.Pour, "HandleDangerProceeded", pending);
                    f.ExpectVolumes(50f, 40f);
                }),
                Check("null_event_does_not_authorize_transfer", f =>
                {
                    f.Pending();
                    Set(f.Pour, "_pendingDangerEvent", null);
                    Invoke(f.Pour, "HandleDangerProceeded", new object[] { null });
                    f.ExpectVolumes(50f, 40f);
                    Require(!Get<bool>(f.Pour, "_dangerPourApproved"), "Null event approved pour.");
                }),
                Check("busy_warning_does_not_bind_another_pour", f =>
                {
                    f.Target.type = LiquidType.ConcentratedSulfuricAcid;
                    var controller = f.BusyController();
                    var original = controller.GetCurrentDangerEvent();
                    Invoke(f.Pour, "UpdatePouring", 20f);
                    Require(Get<LiquidContainer>(f.Pour, "_pendingDangerTarget") == null,
                        "Second pour retained a target while another warning was active.");
                    Require(Get<DangerWarningEvent>(f.Pour, "_pendingDangerEvent") == null,
                        "Second pour adopted the first pour's event.");
                    Require(controller.GetCurrentDangerEvent() == original, "Original warning was replaced.");
                    f.ExpectVolumes(50f, 40f);
                }),
                Check("missing_safety_service_blocks_transfer", f =>
                {
                    f.Target.type = LiquidType.ConcentratedSulfuricAcid;
                    Invoke(f.Pour, "UpdatePouring", 20f);
                    f.ExpectVolumes(50f, 40f);
                    Require(Get<LiquidContainer>(f.Pour, "_pendingDangerTarget") == null, "Missing service retained target.");
                    Require(Get<bool>(f.Pour, "_requiresUprightReset"), "Missing service did not require reset.");
                }),
                Check("busy_warning_does_not_authorize_trough", f =>
                {
                    var busy = f.BusyController();
                    var trough = f.Target.gameObject.AddComponent<WaterTrough>();
                    Set(trough, "_danger", busy);
                    Invoke(trough, "TriggerSodiumWarning");
                    Require(Get<DangerWarningEvent>(trough, "_pendingEvent") == null,
                        "Trough adopted another operation's confirmation.");
                    Invoke(trough, "HandleDangerProceeded", busy.GetCurrentDangerEvent());
                    Require(!trough.reactionTriggered, "Unrelated confirmation played the trough effect.");
                }),
                Check("confirmed_overflow_is_accounted_as_spill", f =>
                {
                    f.Target.volume = 495f;
                    var pending = f.Pending();
                    Invoke(f.Pour, "HandleDangerProceeded", pending);
                    f.ExpectVolumes(40f, 500f);
                    float spilled = 0f;
                    foreach (var spill in f.Root.GetComponentsInChildren<LiquidSpill>(true))
                        spilled += spill.volume;
                    Require(Mathf.Abs(spilled - 5f) < 0.001f, "Expected 5 mL overflow; found " + spilled);
                    Require(Mathf.Abs(10f - (f.Target.volume - 495f) - spilled) < 0.001f,
                        "Confirmed transfer lost volume.");
                })
            };

            foreach (var check in checks)
            {
                try
                {
                    using (var fixture = new Fixture()) check.Value(fixture);
                    Debug.Log("[ChemVR][DangerGate] PASS " + check.Key);
                }
                catch (Exception ex)
                {
                    failed++;
                    Debug.LogError("[ChemVR][DangerGate] FAIL " + check.Key + " | " + ex.GetBaseException().Message);
                }
            }

            Debug.Log("[ChemVR][DangerGate] SUMMARY total=" + checks.Length + " failed=" + failed);
            EditorApplication.Exit(failed == 0 ? 0 : 1);
        }

        private static KeyValuePair<string, Action<Fixture>> Check(string name, Action<Fixture> action)
            => new KeyValuePair<string, Action<Fixture>>(name, action);

        private static void Require(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException(message);
        }

        private static void Set(object target, string field, object value)
        {
            var info = target.GetType().GetField(field, PrivateInstance);
            if (info == null) throw new MissingFieldException(target.GetType().Name, field);
            info.SetValue(target, value);
        }

        private static T Get<T>(object target, string field)
        {
            var info = target.GetType().GetField(field, PrivateInstance);
            if (info == null) throw new MissingFieldException(target.GetType().Name, field);
            return (T)info.GetValue(target);
        }

        private static void Invoke(object target, string method, params object[] args)
        {
            var info = target.GetType().GetMethod(method, PrivateInstance);
            if (info == null) throw new MissingMethodException(target.GetType().Name, method);
            info.Invoke(target, args);
        }

        private sealed class Fixture : IDisposable
        {
            public readonly GameObject Root;
            public readonly LiquidContainer Source;
            public readonly LiquidContainer Target;
            public readonly PourableLiquid Pour;
            private readonly GameObject services;
            private readonly FieldInfo locatorField;
            private readonly object previousLocator;

            public Fixture()
            {
                Root = new GameObject("[DangerGate self-test]");
                services = Child("Services", false);
                var locator = services.AddComponent<ServiceLocator>();
                locatorField = typeof(ServiceLocator).GetField("_instance", BindingFlags.Static | BindingFlags.NonPublic);
                if (locatorField == null) throw new MissingFieldException("ServiceLocator", "_instance");
                previousLocator = locatorField.GetValue(null);
                locatorField.SetValue(null, locator);

                var source = Child("Source", false);
                Source = source.AddComponent<LiquidContainer>();
                Source.type = LiquidType.Water;
                Source.volume = 50f;
                Source.liquidColor = Color.cyan;
                Pour = source.AddComponent<PourableLiquid>();
                Pour.pourPoint = source.transform;
                Set(Pour, "_container", Source);

                var target = Child("Target", true);
                target.transform.position = new Vector3(0f, -0.3f, 0f);
                Target = target.AddComponent<LiquidContainer>();
                Target.type = LiquidType.Water;
                Target.volume = 40f;
                target.AddComponent<BoxCollider>().size = Vector3.one * 0.1f;
                Physics.SyncTransforms();
            }

            private GameObject Child(string name, bool active)
            {
                var child = new GameObject(name);
                child.SetActive(active);
                child.transform.SetParent(Root.transform, false);
                return child;
            }

            public DangerWarningEvent Pending()
            {
                var pending = new DangerWarningEvent { level = DangerLevel.Critical, dangerType = "self_test" };
                Set(Pour, "_pendingDangerTarget", Target);
                Set(Pour, "_pendingDangerEvent", pending);
                Set(Pour, "_pendingDangerSourceType", Source.type);
                Set(Pour, "_pendingDangerColor", Source.liquidColor);
                Set(Pour, "_pendingDangerVolume", 10f);
                Set(Pour, "_dangerBlocked", true);
                return pending;
            }

            public DangerWarningController BusyController()
            {
                var controller = services.AddComponent<DangerWarningController>();
                Set(controller, "_state", DangerResponseState.AwaitingConfirmation);
                Set(controller, "_currentEvent", new DangerWarningEvent { dangerType = "another_operation" });
                ServiceLocator.Register(controller);
                Set(Pour, "_dangerController", controller);
                return controller;
            }

            public void ExpectVolumes(float source, float target)
            {
                Require(Mathf.Abs(Source.volume - source) < 0.001f, "Source volume=" + Source.volume);
                Require(Mathf.Abs(Target.volume - target) < 0.001f, "Target volume=" + Target.volume);
            }

            public void Dispose()
            {
                UnityEngine.Object.DestroyImmediate(Root);
                locatorField.SetValue(null, previousLocator);
            }
        }
    }
}
#endif
