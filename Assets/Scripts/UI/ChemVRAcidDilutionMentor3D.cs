using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using ChemistryLab.Audio;
using ChemistryLab.Stations;

namespace ChemistryLab.UI
{
    /// <summary>
    /// Self-contained 3D teaching mentor for the sulfuric-acid dilution station.
    /// It intentionally does not depend on the legacy 2D portrait projector or
    /// on the global visual-enhancement switch. The generated character is a
    /// replaceable 3D fallback until a licensed VRM prefab is imported.
    /// </summary>
    public sealed class ChemVRAcidDilutionMentor3D : MonoBehaviour
    {
        private const string ExperimentId = "exp_acid_dilution";
        private const string MentorName = "ChemVR Acid Mentor 3D";
        private readonly Color coatColor = new Color(0.92f, 0.96f, 0.98f, 1f);
        private readonly Color accentColor = new Color(0.12f, 0.78f, 0.88f, 1f);
        private readonly Color hairColor = new Color(0.08f, 0.11f, 0.18f, 1f);

        private ChemVRStationRef _station;
        private GameObject _mentorRoot;
        private GameObject _menu;
        private GameObject _speechBubble;
        private Transform _teachingSet;
        private TMP_Text _speechText;
        private Transform _head;
        private Transform _leftArm;
        private Transform _rightArm;
        private Transform _leftHand;
        private Transform _rightHand;
        private Transform _leftWristAnchor;
        private Transform _rightWristAnchor;
        private Renderer[] _glowRenderers;
        private float _phase;
        private Vector3 _mentorBasePosition;
        private bool _menuOpen;
        private bool _speaking;
        private bool _built;
        private Coroutine _retry;
        private Coroutine _speechHideRoutine;
        private ChemistryLab.ExperimentFlowController _flow;

        // The desktop mentor is intentionally installed after the scene has
        // loaded. Its visual body uses only ordinary MeshRenderers and empty
        // bone transforms; runtime Avatar/SkinnedMesh/XR construction is kept
        // disabled because it can crash Tuanjie in native code.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Install()
        {
            if (FindObjectOfType<ChemVRAcidDilutionMentor3D>() != null) return;
            new GameObject("ChemVR Acid Dilution Mentor 3D").AddComponent<ChemVRAcidDilutionMentor3D>();
        }

        private void Start()
        {
            _flow = FindObjectOfType<ChemistryLab.ExperimentFlowController>();
            if (_flow != null)
            {
                _flow.OnExperimentStarted += HandleExperimentStarted;
                _flow.OnStepStarted += HandleStepStarted;
            }
            _retry = StartCoroutine(BuildWhenStationReady());
        }

        private IEnumerator BuildWhenStationReady()
        {
            for (int i = 0; i < 120 && !_built; i++)
            {
                _station = ChemVRStationRef.FindStation(ExperimentId);
                if (_station != null && _station.mentorSlot != null)
                {
                    BuildStationAndMentor();
                    _built = true;
                    yield break;
                }
                yield return new WaitForSecondsRealtime(0.25f);
            }
        }

        private void Update()
        {
            if (!_built || _mentorRoot == null) return;
            _phase += Time.unscaledDeltaTime * 1.25f;

            Vector3 position = _mentorBasePosition;
            position.y += Mathf.Sin(_phase * 0.8f) * 0.008f;
            _mentorRoot.transform.localPosition = position;

            Camera camera = Camera.main;
            if (camera != null && _head != null)
            {
                Vector3 direction = camera.transform.position - _head.position;
                direction.y = 0f;
                if (direction.sqrMagnitude > 0.01f)
                {
                    Quaternion target = Quaternion.LookRotation(direction.normalized);
                    _head.rotation = Quaternion.Slerp(_head.rotation, target, Time.unscaledDeltaTime * 2.6f);
                }
            }
            if (camera != null && _speechBubble != null && _speechBubble.activeSelf)
            {
                FaceTowardCamera(_speechBubble.transform, camera, 5f);
            }
            if (camera != null && _menu != null && _menu.activeSelf)
            {
                _menu.transform.position = _mentorRoot.transform.position +
                    camera.transform.right * 0.92f +
                    Vector3.up * 0.82f +
                    camera.transform.forward * 0.32f;
                FaceTowardCamera(_menu.transform, camera, 7f);
            }
            if (camera != null && _teachingSet != null)
            {
                FaceTowardCamera(FindChild(_teachingSet, "WaterLabel"), camera, 8f);
                FaceTowardCamera(FindChild(_teachingSet, "AcidLabel"), camera, 8f);
                FaceTowardCamera(FindChild(_teachingSet, "SafetyLabel"), camera, 8f);
            }

            if (_leftArm != null)
                _leftArm.localRotation = Quaternion.Euler(18f + Mathf.Sin(_phase) * 6f, 0f, 14f);
            if (_rightArm != null)
                _rightArm.localRotation = _speaking
                    ? Quaternion.Euler(-42f + Mathf.Sin(_phase * 2f) * 5f, 0f, -18f)
                    : Quaternion.Euler(25f + Mathf.Sin(_phase + 1.2f) * 5f, 0f, -18f);

            float pulse = _speaking ? 1.35f + Mathf.Sin(_phase * 4f) * 0.25f : 0.85f + Mathf.Sin(_phase * 1.6f) * 0.08f;
            foreach (Renderer renderer in _glowRenderers)
            {
                if (renderer == null) continue;
                Material[] materials = renderer.sharedMaterials;
                for (int i = 0; i < materials.Length; i++)
                {
                    Material material = materials[i];
                    if (material != null && material.HasProperty("_EmissionColor"))
                        material.SetColor("_EmissionColor", accentColor * pulse);
                }
            }

            if (Input.GetMouseButtonDown(0) && Camera.main != null)
                TryDesktopClick(Camera.main.ScreenPointToRay(Input.mousePosition));
        }

        private void OnDestroy()
        {
            if (_retry != null) StopCoroutine(_retry);
            if (_speechHideRoutine != null) StopCoroutine(_speechHideRoutine);
            if (_flow != null)
            {
                _flow.OnExperimentStarted -= HandleExperimentStarted;
                _flow.OnStepStarted -= HandleStepStarted;
            }
        }

        private void BuildStationAndMentor()
        {
            CreateAcidDilutionTeachingSet();

            Transform slot = _station.mentorSlot;
            _mentorRoot = new GameObject(MentorName);
            _mentorRoot.transform.SetParent(slot, false);
            // Always use the deterministic desktop-safe fallback. A Resources
            // prefab may contain an Animator, XR interactables, or duplicate
            // colliders and must not be loaded implicitly at runtime.
            BuildCharacter(_mentorRoot.transform);
            _mentorRoot.transform.localPosition = new Vector3(0.25f, 0.02f, 0.12f);
            _mentorRoot.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
            _mentorRoot.transform.localScale = Vector3.one * 0.86f;
            _mentorBasePosition = _mentorRoot.transform.localPosition;
            _glowRenderers = _mentorRoot.GetComponentsInChildren<Renderer>(true);

            BuildInteraction(_mentorRoot);
            BuildNamePlate(slot);
            BuildSpeechBubble(slot);
            CreateMentorLight(slot);
        }

        private void BuildCharacter(Transform root)
        {
            Material coat = CreateMaterial("Mentor Coat", coatColor, 0.05f, 0.62f);
            Material blue = CreateMaterial("Mentor Accent", new Color(0.12f, 0.42f, 0.72f, 1f), 0.05f, 0.72f);
            Material skin = CreateMaterial("Mentor Skin", new Color(1f, 0.70f, 0.60f, 1f), 0f, 0.48f);
            Material hair = CreateMaterial("Mentor Hair", hairColor, 0.15f, 0.8f);
            Material dark = CreateMaterial("Mentor Dark", new Color(0.05f, 0.08f, 0.12f, 1f), 0.2f, 0.7f);
            Material glow = CreateMaterial("Mentor Glow", accentColor, 0.15f, 0.72f);
            if (glow.HasProperty("_EmissionColor"))
            {
                glow.EnableKeyword("_EMISSION");
                glow.SetColor("_EmissionColor", accentColor * 1.2f);
            }

            Dictionary<string, Transform> bones = BuildHumanoidBones(root);
            _head = bones["Head"];
            _leftArm = bones["LeftUpperArm"];
            _rightArm = bones["RightUpperArm"];
            _leftHand = bones["LeftHand"];
            _rightHand = bones["RightHand"];

            // Keep each primitive as an ordinary MeshRenderer. Parenting only
            // the limbs/head to their empty bone transforms preserves safe,
            // readable teaching gestures without invoking Unity's runtime
            // skinning or AvatarBuilder code.
            CreatePrimitive(PrimitiveType.Capsule, root, "Torso", new Vector3(0f, 0.94f, 0f),
                new Vector3(0.34f, 0.39f, 0.23f), coat);
            CreatePrimitive(PrimitiveType.Capsule, root, "Waist", new Vector3(0f, 0.64f, 0f),
                new Vector3(0.29f, 0.22f, 0.20f), coat);
            CreatePrimitive(PrimitiveType.Capsule, root, "Skirt", new Vector3(0f, 0.49f, 0f),
                new Vector3(0.30f, 0.22f, 0.20f), dark);

            CreatePrimitive(PrimitiveType.Capsule, bones["LeftUpperLeg"], "LeftThigh",
                new Vector3(0f, -0.11f, 0f), new Vector3(0.11f, 0.21f, 0.11f), dark);
            CreatePrimitive(PrimitiveType.Capsule, bones["RightUpperLeg"], "RightThigh",
                new Vector3(0f, -0.11f, 0f), new Vector3(0.11f, 0.21f, 0.11f), dark);
            CreatePrimitive(PrimitiveType.Capsule, bones["LeftLowerLeg"], "LeftShin",
                new Vector3(0f, -0.09f, 0f), new Vector3(0.085f, 0.18f, 0.085f), dark);
            CreatePrimitive(PrimitiveType.Capsule, bones["RightLowerLeg"], "RightShin",
                new Vector3(0f, -0.09f, 0f), new Vector3(0.085f, 0.18f, 0.085f), dark);
            CreatePrimitive(PrimitiveType.Cube, bones["LeftFoot"], "LeftShoe",
                new Vector3(0f, 0f, 0.05f), new Vector3(0.14f, 0.07f, 0.22f), blue);
            CreatePrimitive(PrimitiveType.Cube, bones["RightFoot"], "RightShoe",
                new Vector3(0f, 0f, 0.05f), new Vector3(0.14f, 0.07f, 0.22f), blue);

            CreatePrimitive(PrimitiveType.Capsule, bones["LeftUpperArm"], "LeftUpperArm",
                new Vector3(0f, -0.10f, 0f), new Vector3(0.085f, 0.20f, 0.085f), coat);
            CreatePrimitive(PrimitiveType.Capsule, bones["RightUpperArm"], "RightUpperArm",
                new Vector3(0f, -0.10f, 0f), new Vector3(0.085f, 0.20f, 0.085f), coat);
            CreatePrimitive(PrimitiveType.Capsule, bones["LeftLowerArm"], "LeftForearm",
                new Vector3(0f, -0.09f, 0f), new Vector3(0.068f, 0.18f, 0.068f), coat);
            CreatePrimitive(PrimitiveType.Capsule, bones["RightLowerArm"], "RightForearm",
                new Vector3(0f, -0.09f, 0f), new Vector3(0.068f, 0.18f, 0.068f), coat);
            CreatePrimitive(PrimitiveType.Sphere, bones["LeftHand"], "LeftGlove",
                new Vector3(0f, 0f, 0.04f), Vector3.one * 0.10f, blue);
            CreatePrimitive(PrimitiveType.Sphere, bones["RightHand"], "RightGlove",
                new Vector3(0f, 0f, 0.04f), Vector3.one * 0.10f, blue);

            CreatePrimitive(PrimitiveType.Cylinder, bones["Neck"], "Neck",
                Vector3.zero, new Vector3(0.10f, 0.10f, 0.10f), skin);
            CreatePrimitive(PrimitiveType.Sphere, bones["Head"], "Head",
                Vector3.zero, new Vector3(0.25f, 0.28f, 0.22f), skin);
            CreatePrimitive(PrimitiveType.Sphere, bones["Head"], "HairCap",
                new Vector3(0f, 0.10f, -0.02f), new Vector3(0.26f, 0.16f, 0.23f), hair);
            CreatePrimitive(PrimitiveType.Cube, bones["Head"], "HairFringe",
                new Vector3(0f, 0.065f, 0.095f), new Vector3(0.20f, 0.055f, 0.025f), hair);
            CreatePrimitive(PrimitiveType.Cube, bones["Head"], "EyeL",
                new Vector3(-0.058f, 0.005f, 0.104f), new Vector3(0.048f, 0.012f, 0.008f), dark);
            CreatePrimitive(PrimitiveType.Cube, bones["Head"], "EyeR",
                new Vector3(0.058f, 0.005f, 0.104f), new Vector3(0.048f, 0.012f, 0.008f), dark);
            CreatePrimitive(PrimitiveType.Cube, bones["Head"], "Goggles",
                new Vector3(0f, 0.075f, 0.104f), new Vector3(0.22f, 0.022f, 0.012f), glow);
            CreatePrimitive(PrimitiveType.Cube, root, "Badge",
                new Vector3(0f, 1.04f, 0.22f), new Vector3(0.11f, 0.07f, 0.018f), glow);
            GameObject clipboard = CreatePrimitive(PrimitiveType.Cube, bones["RightHand"], "Clipboard",
                new Vector3(0f, -0.02f, 0.10f), new Vector3(0.13f, 0.18f, 0.025f), blue);
            clipboard.transform.localRotation = Quaternion.Euler(18f, 0f, -12f);
            CreatePrimitive(PrimitiveType.Cube, root, "SafetyStripe",
                new Vector3(0f, 0.73f, 0.19f), new Vector3(0.34f, 0.025f, 0.02f), glow);

            _leftWristAnchor = CreateWristAnchor(_leftHand, "LeftWristAnchor", blue);
            _rightWristAnchor = CreateWristAnchor(_rightHand, "RightWristAnchor", blue);
            _glowRenderers = root.GetComponentsInChildren<Renderer>(true);
        }

        private static Dictionary<string, Transform> BuildHumanoidBones(Transform root)
        {
            var bones = new Dictionary<string, Transform>();
            Transform hips = CreateBone(root, "Hips", root, new Vector3(0f, 0.49f, 0f));
            Transform spine = CreateBone(root, "Spine", hips, new Vector3(0f, 0.23f, 0f));
            Transform chest = CreateBone(root, "Chest", spine, new Vector3(0f, 0.22f, 0f));
            Transform neck = CreateBone(root, "Neck", chest, new Vector3(0f, 0.28f, 0f));
            Transform head = CreateBone(root, "Head", neck, new Vector3(0f, 0.23f, 0f));

            Transform leftUpperArm = CreateBone(root, "LeftUpperArm", chest, new Vector3(-0.28f, 0.08f, 0f));
            Transform leftLowerArm = CreateBone(root, "LeftLowerArm", leftUpperArm, new Vector3(-0.06f, -0.22f, 0f));
            Transform leftHand = CreateBone(root, "LeftHand", leftLowerArm, new Vector3(-0.02f, -0.19f, 0.02f));
            Transform rightUpperArm = CreateBone(root, "RightUpperArm", chest, new Vector3(0.28f, 0.08f, 0f));
            Transform rightLowerArm = CreateBone(root, "RightLowerArm", rightUpperArm, new Vector3(0.06f, -0.22f, 0f));
            Transform rightHand = CreateBone(root, "RightHand", rightLowerArm, new Vector3(0.02f, -0.19f, 0.02f));

            Transform leftUpperLeg = CreateBone(root, "LeftUpperLeg", hips, new Vector3(-0.10f, -0.04f, 0f));
            Transform leftLowerLeg = CreateBone(root, "LeftLowerLeg", leftUpperLeg, new Vector3(0f, -0.28f, 0f));
            Transform leftFoot = CreateBone(root, "LeftFoot", leftLowerLeg, new Vector3(0f, -0.18f, 0.04f));
            Transform rightUpperLeg = CreateBone(root, "RightUpperLeg", hips, new Vector3(0.10f, -0.04f, 0f));
            Transform rightLowerLeg = CreateBone(root, "RightLowerLeg", rightUpperLeg, new Vector3(0f, -0.28f, 0f));
            Transform rightFoot = CreateBone(root, "RightFoot", rightLowerLeg, new Vector3(0f, -0.18f, 0.04f));

            bones["Hips"] = hips;
            bones["Spine"] = spine;
            bones["Chest"] = chest;
            bones["Neck"] = neck;
            bones["Head"] = head;
            bones["LeftUpperArm"] = leftUpperArm;
            bones["LeftLowerArm"] = leftLowerArm;
            bones["LeftHand"] = leftHand;
            bones["RightUpperArm"] = rightUpperArm;
            bones["RightLowerArm"] = rightLowerArm;
            bones["RightHand"] = rightHand;
            bones["LeftUpperLeg"] = leftUpperLeg;
            bones["LeftLowerLeg"] = leftLowerLeg;
            bones["LeftFoot"] = leftFoot;
            bones["RightUpperLeg"] = rightUpperLeg;
            bones["RightLowerLeg"] = rightLowerLeg;
            bones["RightFoot"] = rightFoot;
            return bones;
        }

        private static Transform CreateBone(Transform root, string name, Transform parent, Vector3 localPosition)
        {
            GameObject boneObject = new GameObject(name);
            boneObject.transform.SetParent(parent, false);
            boneObject.transform.localPosition = localPosition;
            boneObject.transform.localRotation = Quaternion.identity;
            boneObject.transform.localScale = Vector3.one;
            return boneObject.transform;
        }

#if false
        private static List<Transform> GetBoneList(Dictionary<string, Transform> bones)
        {
            string[] names =
            {
                "Hips", "Spine", "Chest", "Neck", "Head",
                "LeftUpperArm", "LeftLowerArm", "LeftHand",
                "RightUpperArm", "RightLowerArm", "RightHand",
                "LeftUpperLeg", "LeftLowerLeg", "LeftFoot",
                "RightUpperLeg", "RightLowerLeg", "RightFoot"
            };
            var list = new List<Transform>(names.Length);
            for (int i = 0; i < names.Length; i++) list.Add(bones[names[i]]);
            return list;
        }

        private static void BuildSingleSkinnedMesh(Transform root, List<MeshPart> parts,
            Dictionary<string, Transform> bones)
        {
            var materials = new List<Material>();
            var vertices = new List<Vector3>();
            var normals = new List<Vector3>();
            var uvs = new List<Vector2>();
            var weights = new List<BoneWeight>();
            var submeshTriangles = new List<List<int>>();
            var sharedVertices = new Dictionary<VertexKey, int>();
            List<Transform> boneList = GetBoneList(bones);

            for (int partIndex = 0; partIndex < parts.Count; partIndex++)
            {
                MeshPart part = parts[partIndex];
                if (part == null || part.bone == null || part.material == null) continue;
                int materialIndex = materials.IndexOf(part.material);
                if (materialIndex < 0)
                {
                    materialIndex = materials.Count;
                    materials.Add(part.material);
                    submeshTriangles.Add(new List<int>());
                }

                GameObject temporary = GameObject.CreatePrimitive(part.primitive);
                temporary.name = "MentorMeshPart_" + part.name;
                temporary.transform.SetParent(root, false);
                temporary.transform.localPosition = part.position;
                temporary.transform.localRotation = Quaternion.Euler(part.rotation);
                temporary.transform.localScale = part.scale;

                MeshFilter filter = temporary.GetComponent<MeshFilter>();
                Mesh source = filter != null ? filter.sharedMesh : null;
                if (source == null)
                {
                    UnityEngine.Object.Destroy(temporary);
                    continue;
                }

                Matrix4x4 transformMatrix = root.worldToLocalMatrix * temporary.transform.localToWorldMatrix;
                Matrix4x4 normalMatrix = transformMatrix.inverse.transpose;
                int boneIndex = boneList.IndexOf(part.bone);
                Vector2[] sourceUvs = source.uv;
                Vector3[] sourceNormals = source.normals;
                int[] vertexMap = new int[source.vertexCount];

                for (int i = 0; i < source.vertexCount; i++)
                {
                    Vector3 vertex = transformMatrix.MultiplyPoint3x4(source.vertices[i]);
                    VertexKey key = new VertexKey
                    {
                        x = Mathf.RoundToInt(vertex.x * 10000f),
                        y = Mathf.RoundToInt(vertex.y * 10000f),
                        z = Mathf.RoundToInt(vertex.z * 10000f),
                        material = materialIndex,
                        bone = boneIndex
                    };

                    int destinationIndex;
                    if (!sharedVertices.TryGetValue(key, out destinationIndex))
                    {
                        destinationIndex = vertices.Count;
                        sharedVertices.Add(key, destinationIndex);
                        vertices.Add(vertex);
                        Vector3 normal = sourceNormals != null && sourceNormals.Length > i
                            ? normalMatrix.MultiplyVector(sourceNormals[i]).normalized
                            : Vector3.up;
                        normals.Add(normal);
                        uvs.Add(sourceUvs != null && sourceUvs.Length > i ? sourceUvs[i] : Vector2.zero);
                        weights.Add(new BoneWeight { boneIndex0 = Mathf.Max(0, boneIndex), weight0 = 1f });
                    }
                    else if (sourceNormals != null && sourceNormals.Length > i)
                    {
                        normals[destinationIndex] = (normals[destinationIndex] +
                            normalMatrix.MultiplyVector(sourceNormals[i]).normalized).normalized;
                    }
                    vertexMap[i] = destinationIndex;
                }

                int[] sourceTriangles = source.triangles;
                for (int i = 0; i < sourceTriangles.Length; i++)
                    submeshTriangles[materialIndex].Add(vertexMap[sourceTriangles[i]]);

                UnityEngine.Object.Destroy(temporary);
            }

            Mesh mesh = new Mesh { name = "ChemVR Mentor LowPoly SingleMesh" };
            mesh.indexFormat = vertices.Count > 65535 ? IndexFormat.UInt32 : IndexFormat.UInt16;
            mesh.SetVertices(vertices);
            mesh.SetNormals(normals);
            mesh.SetUVs(0, uvs);
            mesh.boneWeights = weights.ToArray();
            mesh.bindposes = BuildBindPoses(root, boneList);
            mesh.subMeshCount = materials.Count;
            for (int i = 0; i < submeshTriangles.Count; i++)
                mesh.SetTriangles(submeshTriangles[i], i, true);
            mesh.RecalculateBounds();

            SkinnedMeshRenderer renderer = root.gameObject.AddComponent<SkinnedMeshRenderer>();
            renderer.name = "MentorSingleSkinnedMesh";
            renderer.sharedMesh = mesh;
            renderer.bones = boneList.ToArray();
            renderer.rootBone = bones["Hips"];
            renderer.sharedMaterials = materials.ToArray();
            renderer.updateWhenOffscreen = true;
        }

        private static Matrix4x4[] BuildBindPoses(Transform root, List<Transform> bones)
        {
            var bindPoses = new Matrix4x4[bones.Count];
            Matrix4x4 rootMatrix = root.localToWorldMatrix;
            for (int i = 0; i < bones.Count; i++)
                bindPoses[i] = bones[i].worldToLocalMatrix * rootMatrix;
            return bindPoses;
        }

        private static void ConfigureHumanoidAvatar(Transform root, Dictionary<string, Transform> bones)
        {
            if (!BuildRuntimeHumanoidAvatar)
            {
                Debug.Log("[ChemVR] Procedural mentor Humanoid avatar assignment is disabled for desktop stability; bone hierarchy and IK remain active.", root);
                return;
            }

            Animator animator = root.GetComponent<Animator>();
            if (animator == null)
            {
                try
                {
                    animator = root.gameObject.AddComponent<Animator>();
                }
                catch (Exception exception)
                {
                    Debug.LogWarning("[ChemVR] Could not add Animator to the procedural mentor; continuing with procedural IK. " + exception.Message, root);
                    return;
                }
            }
            if (animator == null)
            {
                Debug.LogWarning("[ChemVR] Animator is unavailable on the procedural mentor; continuing with procedural IK.", root);
                return;
            }
            var human = new List<HumanBone>
            {
                HumanBone("Hips", "Hips"),
                HumanBone("Spine", "Spine"),
                HumanBone("Chest", "Chest"),
                HumanBone("Neck", "Neck"),
                HumanBone("Head", "Head"),
                HumanBone("LeftUpperArm", "LeftUpperArm"),
                HumanBone("LeftLowerArm", "LeftLowerArm"),
                HumanBone("LeftHand", "LeftHand"),
                HumanBone("RightUpperArm", "RightUpperArm"),
                HumanBone("RightLowerArm", "RightLowerArm"),
                HumanBone("RightHand", "RightHand"),
                HumanBone("LeftUpperLeg", "LeftUpperLeg"),
                HumanBone("LeftLowerLeg", "LeftLowerLeg"),
                HumanBone("LeftFoot", "LeftFoot"),
                HumanBone("RightUpperLeg", "RightUpperLeg"),
                HumanBone("RightLowerLeg", "RightLowerLeg"),
                HumanBone("RightFoot", "RightFoot")
            };
            List<Transform> boneList = GetBoneList(bones);
            var skeleton = new SkeletonBone[boneList.Count + 1];
            skeleton[0] = Skeleton(root);
            for (int i = 0; i < boneList.Count; i++) skeleton[i + 1] = Skeleton(boneList[i]);

            var description = new HumanDescription
            {
                human = human.ToArray(),
                skeleton = skeleton,
                upperArmTwist = 0.5f,
                lowerArmTwist = 0.5f,
                upperLegTwist = 0.5f,
                lowerLegTwist = 0.5f,
                armStretch = 0.05f,
                legStretch = 0.05f,
                feetSpacing = 0.08f,
                hasTranslationDoF = false
            };
            Avatar avatar = null;
            try
            {
                avatar = AvatarBuilder.BuildHumanAvatar(root.gameObject, description);
            }
            catch (Exception exception)
            {
                Debug.LogWarning("[ChemVR] Humanoid avatar build failed; continuing with procedural IK. " + exception.Message, root);
                return;
            }
            if (avatar != null && avatar.isValid && avatar.isHuman)
            {
                avatar.name = "ChemVR Mentor Humanoid Avatar";
                try
                {
                    animator.avatar = avatar;
                    animator.applyRootMotion = false;
                }
                catch (Exception exception)
                {
                    UnityEngine.Object.Destroy(avatar);
                    Debug.LogWarning("[ChemVR] Humanoid avatar assignment failed; continuing with procedural IK. " + exception.Message, root);
                }
            }
            else if (avatar != null)
            {
                UnityEngine.Object.Destroy(avatar);
                Debug.LogWarning("[ChemVR] Mentor Humanoid Avatar validation failed; procedural IK remains active.", root);
            }
        }

        private static HumanBone HumanBone(string humanName, string boneName)
        {
            return new HumanBone
            {
                humanName = humanName,
                boneName = boneName,
                limit = new HumanLimit { useDefaultValues = true }
            };
        }

        private static SkeletonBone Skeleton(Transform transform)
        {
            return new SkeletonBone
            {
                name = transform.name,
                position = transform.localPosition,
                rotation = transform.localRotation,
                scale = transform.localScale
            };
        }

        private static void AddSegmentedColliders(Transform root, Dictionary<string, Transform> bones)
        {
            AddCapsuleCollider(bones["Head"], "HeadCollider", 0.22f, 0.46f, Vector3.zero);
            AddCapsuleCollider(bones["Chest"], "ChestCollider", 0.26f, 0.58f, new Vector3(0f, -0.12f, 0f));
            AddCapsuleCollider(bones["Hips"], "HipsCollider", 0.22f, 0.42f, new Vector3(0f, -0.05f, 0f));
            AddCapsuleCollider(bones["LeftUpperArm"], "LeftUpperArmCollider", 0.09f, 0.42f, new Vector3(0f, -0.10f, 0f));
            AddCapsuleCollider(bones["RightUpperArm"], "RightUpperArmCollider", 0.09f, 0.42f, new Vector3(0f, -0.10f, 0f));
            AddCapsuleCollider(bones["LeftLowerArm"], "LeftForearmCollider", 0.075f, 0.36f, new Vector3(0f, -0.09f, 0f));
            AddCapsuleCollider(bones["RightLowerArm"], "RightForearmCollider", 0.075f, 0.36f, new Vector3(0f, -0.09f, 0f));
            AddCapsuleCollider(bones["LeftUpperLeg"], "LeftThighCollider", 0.11f, 0.43f, new Vector3(0f, -0.11f, 0f));
            AddCapsuleCollider(bones["RightUpperLeg"], "RightThighCollider", 0.11f, 0.43f, new Vector3(0f, -0.11f, 0f));
            AddCapsuleCollider(bones["LeftLowerLeg"], "LeftShinCollider", 0.085f, 0.36f, new Vector3(0f, -0.10f, 0f));
            AddCapsuleCollider(bones["RightLowerLeg"], "RightShinCollider", 0.085f, 0.36f, new Vector3(0f, -0.10f, 0f));
        }

        private static void AddCapsuleCollider(Transform bone, string name, float radius, float height, Vector3 localPosition)
        {
            GameObject colliderObject = new GameObject(name);
            colliderObject.transform.SetParent(bone, false);
            colliderObject.transform.localPosition = localPosition;
            CapsuleCollider collider = colliderObject.AddComponent<CapsuleCollider>();
            collider.radius = radius;
            collider.height = height;
            collider.direction = 1;
            collider.isTrigger = true;
        }
#endif

        private static Transform CreateWristAnchor(Transform hand, string name, Material material)
        {
            GameObject anchor = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            anchor.name = name;
            anchor.transform.SetParent(hand, false);
            anchor.transform.localPosition = new Vector3(0f, -0.05f, 0.08f);
            anchor.transform.localScale = Vector3.one * 0.075f;
            Collider collider = anchor.GetComponent<Collider>();
            if (collider != null) UnityEngine.Object.Destroy(collider);
            Renderer renderer = anchor.GetComponent<Renderer>();
            if (renderer != null) renderer.sharedMaterial = material;
            return anchor.transform;
        }

        private void BuildInteraction(GameObject root)
        {
            BoxCollider collider = root.AddComponent<BoxCollider>();
            collider.center = new Vector3(0f, 0.82f, 0.02f);
            collider.size = new Vector3(0.72f, 1.72f, 0.45f);
        }

        private void BuildNamePlate(Transform slot)
        {
            GameObject plate = new GameObject("Mentor3DNamePlate");
            plate.transform.SetParent(slot, false);
            plate.transform.localPosition = new Vector3(0.25f, 2.08f, 0.05f);
            TextMeshPro text = plate.AddComponent<TextMeshPro>();
            text.text = "小蓝 · 实验导师";
            text.fontSize = 0.28f;
            text.alignment = TextAlignmentOptions.Center;
            text.color = new Color(0.72f, 0.96f, 1f, 1f);
            text.enableWordWrapping = false;
            TMP_FontAsset font = FindUsableFont();
            if (font != null) text.font = font;
        }

        private void BuildSpeechBubble(Transform slot)
        {
            GameObject canvasObject = new GameObject("Mentor3DSpeechBubble",
                typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvasObject.transform.SetParent(slot, false);
            canvasObject.transform.localPosition = new Vector3(0.25f, 2.36f, 0.04f);
            canvasObject.transform.localScale = Vector3.one * 0.0022f;

            Canvas canvas = canvasObject.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.worldCamera = Camera.main;

            RectTransform canvasRect = canvasObject.GetComponent<RectTransform>();
            canvasRect.sizeDelta = new Vector2(520f, 122f);

            Image background = CreateUiImage(canvasObject.transform, "Background",
                new Color(0.03f, 0.10f, 0.15f, 0.94f), new Vector2(520f, 122f), Vector2.zero);
            background.raycastTarget = false;

            _speechText = CreateUiText(canvasObject.transform, "Text", string.Empty, 22f,
                new Vector2(0f, -2f), new Vector2(486f, 92f),
                new Color(0.90f, 0.98f, 1f, 1f));
            _speechText.alignment = TextAlignmentOptions.Center;
            _speechText.enableWordWrapping = true;
            _speechText.raycastTarget = false;

            _speechBubble = canvasObject;
            _speechBubble.SetActive(false);
        }

        private void CreateMentorLight(Transform slot)
        {
            GameObject lightObject = new GameObject("Acid Mentor Key Light");
            lightObject.transform.SetParent(slot, false);
            lightObject.transform.localPosition = new Vector3(0.15f, 1.30f, -0.45f);
            Light light = lightObject.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = new Color(0.35f, 0.78f, 1f, 1f);
            light.intensity = 0.85f;
            light.range = 2.2f;
            light.shadows = LightShadows.None;
        }

        private void CreateAcidDilutionTeachingSet()
        {
            Transform parent = _station.transform.Find("AcidDilutionTeachingSet");
            if (parent != null)
            {
                _teachingSet = parent;
                return;
            }

            GameObject root = new GameObject("AcidDilutionTeachingSet");
            root.transform.SetParent(_station.transform, false);
            _teachingSet = root.transform;

            Material amber = CreateMaterial("Safety Amber", new Color(1f, 0.48f, 0.12f, 1f), 0.05f, 0.6f);
            amber.EnableKeyword("_EMISSION");
            amber.SetColor("_EmissionColor", new Color(1f, 0.24f, 0.04f, 1f) * 0.45f);
            Material cyan = CreateMaterial("Water Cyan", new Color(0.08f, 0.55f, 0.85f, 1f), 0.05f, 0.7f);

            CreatePrimitive(PrimitiveType.Cube, root.transform, "WaterPad", new Vector3(-0.40f, 0.99f, 0.22f), new Vector3(0.52f, 0.018f, 0.34f), cyan);
            CreatePrimitive(PrimitiveType.Cube, root.transform, "AcidPad", new Vector3(0.42f, 0.99f, 0.22f), new Vector3(0.52f, 0.018f, 0.34f), amber);
            CreateWorldText(root.transform, "WaterLabel", "① 水 H2O", new Vector3(-0.40f, 1.02f, 0.22f), cyan);
            CreateWorldText(root.transform, "AcidLabel", "② 酸 H2SO4", new Vector3(0.42f, 1.02f, 0.22f), amber);
            CreateWorldText(root.transform, "SafetyLabel", "酸入水 · 沿壁慢加 · 边加边搅拌", new Vector3(0f, 1.40f, 0.38f), amber);

            GameObject lightObject = new GameObject("Acid Dilution Focus Light");
            lightObject.transform.SetParent(root.transform, false);
            lightObject.transform.localPosition = new Vector3(0f, 1.65f, 0.25f);
            Light light = lightObject.AddComponent<Light>();
            light.type = LightType.Spot;
            light.color = new Color(1f, 0.60f, 0.28f, 1f);
            light.intensity = 1.2f;
            light.range = 3.0f;
            light.spotAngle = 55f;
            light.shadows = LightShadows.None;
            lightObject.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
        }

        private void ToggleMenu()
        {
            if (_menu == null) BuildMenu();
            _menuOpen = !_menuOpen;
            _menu.SetActive(_menuOpen);
            if (_menuOpen) SpeakWelcome();
        }

        private void BuildMenu()
        {
            GameObject canvasObject = new GameObject("AcidMentorMenu", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvasObject.transform.SetParent(_mentorRoot.transform, false);
            // Put the teaching controls beside the character instead of over
            // the torso and apparatus. The menu is billboarded in Update.
            canvasObject.transform.localPosition = new Vector3(0.88f, 0.82f, 0.18f);
            canvasObject.transform.localScale = Vector3.one * 0.0024f;
            Canvas canvas = canvasObject.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.worldCamera = Camera.main;
            canvasObject.GetComponent<RectTransform>().sizeDelta = new Vector2(540f, 260f);

            Image background = CreateUiImage(canvasObject.transform, "Background", new Color(0.035f, 0.11f, 0.15f, 0.96f), new Vector2(540f, 260f), Vector2.zero);
            background.raycastTarget = true;
            CreateUiText(canvasObject.transform, "Title", "浓硫酸稀释 · 小蓝导师", 30f, new Vector2(0f, 88f), new Vector2(500f, 48f), Color.white);
            CreateUiText(canvasObject.transform, "Hint", "先确认顺序，再开始操作", 20f, new Vector2(0f, 48f), new Vector2(500f, 36f), new Color(0.65f, 0.85f, 0.88f, 1f));

            Button start = CreateUiButton(canvasObject.transform, "Start", "开始实验", new Vector2(-135f, -78f), new Color(0.06f, 0.52f, 0.62f, 1f));
            start.onClick.AddListener(StartExperiment);
            Button explain = CreateUiButton(canvasObject.transform, "Explain", "讲解当前步骤", new Vector2(0f, -78f), new Color(0.18f, 0.34f, 0.42f, 1f));
            explain.onClick.AddListener(ExplainCurrentStep);
            Button close = CreateUiButton(canvasObject.transform, "Close", "关闭", new Vector2(135f, -78f), new Color(0.22f, 0.25f, 0.30f, 1f));
            close.onClick.AddListener(() => { _menuOpen = false; _menu.SetActive(false); });

            _menu = canvasObject;
            _menu.SetActive(false);
        }

        private void StartExperiment()
        {
            var flow = FindObjectOfType<ChemistryLab.ExperimentFlowController>();
            if (flow != null)
            {
                for (int i = 0; i < flow.availableExperiments.Length; i++)
                {
                    if (flow.availableExperiments[i] != null && flow.availableExperiments[i].id == ExperimentId)
                    {
                        flow.SelectExperiment(flow.availableExperiments[i]);
                        break;
                    }
                }
            }
            Speak("好的，我们开始浓硫酸稀释。记住：酸入水，沿壁慢慢加入，并持续搅拌。");
            _menuOpen = false;
            _menu.SetActive(false);
        }

        public void ExplainCurrentStep()
        {
            var flow = _flow != null ? _flow : FindObjectOfType<ChemistryLab.ExperimentFlowController>();
            var step = flow != null ? flow.GetCurrentStepData() : null;
            string speech = step == null
                ? "请先点击开始实验。"
                : "当前步骤是：" + step.title + "。" + (string.IsNullOrEmpty(step.detailedGuide) ? step.description : step.detailedGuide);
            Debug.Log("[ChemVR][导师] 请求讲解当前步骤: " + (step != null ? step.title : "未开始"), this);
            flow?.RequestHint();
            FindObjectOfType<DesktopDemoController>()?.ShowMentorStatus(speech);
            Speak(speech);
        }

        private void HandleExperimentStarted(string experimentId)
        {
            if (experimentId != ExperimentId) return;
            Speak("实验开始。第一步先检查器材，随后量取五十毫升水。");
        }

        private void HandleStepStarted(int stepIndex)
        {
            if (_flow == null || _flow.CurrentExperiment == null || _flow.CurrentExperiment.id != ExperimentId) return;
            var step = _flow.GetCurrentStepData();
            if (step == null) return;
            string guide = string.IsNullOrEmpty(step.detailedGuide) ? step.description : step.detailedGuide;
            Speak("步骤 " + (stepIndex + 1) + "：" + step.title + "。" + guide);
        }

        private void SpeakWelcome()
        {
            Speak("你好，我是小蓝。这个实验最重要的原则是酸入水，千万不要把水倒进浓硫酸。");
        }

        private void Speak(string text)
        {
            if (string.IsNullOrWhiteSpace(text)) return;
            ShowSpeech(text);
            if (TTSSpeaker.Instance == null)
            {
                _speaking = false;
                return;
            }
            _speaking = true;
            TTSSpeaker.Instance.Speak(text, FinishSpeech);
        }

        private void ShowSpeech(string text)
        {
            if (_speechText != null) _speechText.text = text;
            if (_speechBubble != null) _speechBubble.SetActive(true);
            if (_speechHideRoutine != null) StopCoroutine(_speechHideRoutine);
            _speechHideRoutine = StartCoroutine(HideSpeechAfter(
                Mathf.Clamp(4f + text.Length * 0.065f, 6f, 14f)));
        }

        private IEnumerator HideSpeechAfter(float seconds)
        {
            yield return new WaitForSecondsRealtime(seconds);
            FinishSpeech();
        }

        private void FinishSpeech()
        {
            _speaking = false;
            if (_speechBubble != null) _speechBubble.SetActive(false);
            _speechHideRoutine = null;
        }

        private void TryDesktopClick(Ray ray)
        {
            if (_mentorRoot == null || _menuOpen) return;
            if (Physics.Raycast(ray, out RaycastHit hit, 30f) && hit.collider != null &&
                hit.collider.transform.IsChildOf(_mentorRoot.transform))
                ToggleMenu();
        }

        private static GameObject CreatePrimitive(PrimitiveType type, Transform parent, string name, Vector3 position, Vector3 scale, Material material)
        {
            GameObject objectInstance = GameObject.CreatePrimitive(type);
            objectInstance.name = name;
            objectInstance.transform.SetParent(parent, false);
            objectInstance.transform.localPosition = position;
            objectInstance.transform.localScale = scale;
            Collider collider = objectInstance.GetComponent<Collider>();
            if (collider != null) UnityEngine.Object.Destroy(collider);
            Renderer renderer = objectInstance.GetComponent<Renderer>();
            if (renderer != null) renderer.sharedMaterial = material;
            return objectInstance;
        }

        private static Material CreateMaterial(string name, Color color, float metallic, float smoothness)
        {
            Shader shader = Shader.Find("ChemVR/CelShaded") ??
                            Shader.Find("Standard") ??
                            Shader.Find("Unlit/Color");
            Material material = new Material(shader) { name = name };
            material.color = color;
            if (material.HasProperty("_Metallic")) material.SetFloat("_Metallic", metallic);
            if (material.HasProperty("_Glossiness")) material.SetFloat("_Glossiness", smoothness);
            if (material.HasProperty("_Color")) material.SetColor("_Color", color);
            if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", color);
            if (material.HasProperty("_OutlineColor")) material.SetColor("_OutlineColor", new Color(0.025f, 0.04f, 0.07f, 1f));
            if (material.HasProperty("_OutlineWidth")) material.SetFloat("_OutlineWidth", 0.012f);
            if (material.HasProperty("_AmbientOcclusion")) material.SetFloat("_AmbientOcclusion", 0.35f);
            return material;
        }

        private static void CreateWorldText(Transform parent, string name, string value, Vector3 position, Color color)
        {
            GameObject objectInstance = new GameObject(name);
            objectInstance.transform.SetParent(parent, false);
            objectInstance.transform.localPosition = position;
            TextMeshPro text = objectInstance.AddComponent<TextMeshPro>();
            text.text = value;
            text.fontSize = 0.18f;
            text.alignment = TextAlignmentOptions.Center;
            text.color = color;
            text.enableWordWrapping = false;
            TMP_FontAsset font = FindUsableFont();
            if (font != null) text.font = font;
        }

        private static void CreateWorldText(Transform parent, string name, string value, Vector3 position, Material material)
        {
            CreateWorldText(parent, name, value, position,
                material != null ? material.color : Color.white);
        }

        private static Image CreateUiImage(Transform parent, string name, Color color, Vector2 size, Vector2 position)
        {
            GameObject objectInstance = new GameObject(name, typeof(RectTransform), typeof(Image));
            objectInstance.transform.SetParent(parent, false);
            RectTransform rect = objectInstance.GetComponent<RectTransform>();
            rect.sizeDelta = size;
            rect.anchoredPosition = position;
            Image image = objectInstance.GetComponent<Image>();
            image.color = color;
            return image;
        }

        private static void FaceTowardCamera(Transform target, Camera camera, float speed)
        {
            if (target == null || camera == null) return;
            Vector3 direction = camera.transform.position - target.position;
            direction.y = 0f;
            if (direction.sqrMagnitude < 0.001f) return;
            // World-space UI/TextMeshPro uses local -Z as its readable face.
            Quaternion desired = Quaternion.LookRotation(-direction.normalized, Vector3.up);
            target.rotation = Quaternion.Slerp(target.rotation, desired, Time.unscaledDeltaTime * speed);
        }

        private static TMP_Text CreateUiText(Transform parent, string name, string value, float fontSize, Vector2 position, Vector2 size, Color color)
        {
            GameObject objectInstance = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
            objectInstance.transform.SetParent(parent, false);
            RectTransform rect = objectInstance.GetComponent<RectTransform>();
            rect.sizeDelta = size;
            rect.anchoredPosition = position;
            TextMeshProUGUI text = objectInstance.GetComponent<TextMeshProUGUI>();
            text.text = value;
            text.fontSize = fontSize;
            text.alignment = TextAlignmentOptions.Center;
            text.color = color;
            text.enableWordWrapping = true;
            TMP_FontAsset font = FindUsableFont();
            if (font != null) text.font = font;
            return text;
        }

        private static Button CreateUiButton(Transform parent, string name, string label, Vector2 position, Color color)
        {
            GameObject objectInstance = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
            objectInstance.transform.SetParent(parent, false);
            RectTransform rect = objectInstance.GetComponent<RectTransform>();
            rect.sizeDelta = new Vector2(150f, 52f);
            rect.anchoredPosition = position;
            Image image = objectInstance.GetComponent<Image>();
            image.color = color;
            Button button = objectInstance.GetComponent<Button>();
            TMP_Text text = CreateUiText(objectInstance.transform, "Label", label, 20f, Vector2.zero, new Vector2(145f, 48f), Color.white);
            text.raycastTarget = false;
            return button;
        }

        private static TMP_FontAsset FindUsableFont()
        {
            foreach (TMP_FontAsset font in Resources.FindObjectsOfTypeAll<TMP_FontAsset>())
            {
                if (font == null || font.atlasTextures == null || font.atlasTextures.Length == 0) continue;
                if (font.name.IndexOf("NotoSansSC", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    font.name.IndexOf("NotoSansCJK", StringComparison.OrdinalIgnoreCase) >= 0)
                    return font;
            }
            return null;
        }

        private static Transform FindChild(Transform root, string childName)
        {
            if (root == null) return null;
            if (root.name == childName) return root;
            for (int i = 0; i < root.childCount; i++)
            {
                Transform result = FindChild(root.GetChild(i), childName);
                if (result != null) return result;
            }
            return null;
        }
    }
}
