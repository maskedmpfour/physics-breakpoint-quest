using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR;
using UnityEngine.Rendering;

namespace BreakpointVR
{
    /// <summary>
    /// Builds the complete playable arena at runtime. The project intentionally uses
    /// built-in primitives and materials so it has no external asset dependencies.
    /// </summary>
    public sealed class BreakpointGame : MonoBehaviour
    {
        public static BreakpointGame Instance { get; private set; }

        [Header("Player")]
        public float moveSpeed = 2.7f;
        public float snapTurnDegrees = 45f;
        public float snapTurnCooldown = 0.24f;

        private Transform playerRoot;
        private CharacterController characterController;
        private Camera headCamera;
        private PhysicalHand leftHand;
        private PhysicalHand rightHand;
        private InputDevice headDevice;
        private InputDevice leftDevice;
        private InputDevice rightDevice;
        private float turnTimer;
        private float trackingHeightOffset;
        private bool trackingHeightCalibrated;
        private bool initialized;
        private Material floorMat;
        private Material wallMat;
        private Material trimMat;
        private Material crateMat;
        private Material npcMat;
        private Material darkMat;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            DontDestroyOnLoad(gameObject);
            InitializeGame();
        }

        private void InitializeGame()
        {
            if (initialized) return;
            initialized = true;

            Application.targetFrameRate = 72;
            QualitySettings.vSyncCount = 0;
            QualitySettings.antiAliasing = 2;
            QualitySettings.shadowDistance = 18f;
            QualitySettings.shadowCascades = 0;
            QualitySettings.anisotropicFiltering = AnisotropicFiltering.Disable;
            QualitySettings.lodBias = 0.8f;
            QualitySettings.maximumLODLevel = 0;
            Time.fixedDeltaTime = 1f / 72f;
            Time.maximumDeltaTime = 1f / 30f;
            Physics.defaultSolverIterations = 8;
            Physics.defaultSolverVelocityIterations = 2;
            Physics.sleepThreshold = 0.01f;
            Physics.defaultContactOffset = 0.01f;
            Physics.autoSyncTransforms = false;
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.37f, 0.39f, 0.42f);
            RenderSettings.fog = false;

            CreateMaterials();
            CreateLighting();
            CreatePlayer();
            CreateArena();
            CreatePropsAndWeapons();
            CreateNPCs();
            BloodDecalPool.Initialize();
        }

        private void CreateMaterials()
        {
            floorMat = MakeMaterial(new Color(0.20f, 0.22f, 0.24f), 0.08f);
            wallMat = MakeMaterial(new Color(0.32f, 0.35f, 0.38f), 0.05f);
            trimMat = MakeMaterial(new Color(0.95f, 0.38f, 0.08f), 0.1f);
            crateMat = MakeMaterial(new Color(0.42f, 0.29f, 0.16f), 0.0f);
            npcMat = MakeMaterial(new Color(0.20f, 0.34f, 0.39f), 0.0f);
            darkMat = MakeMaterial(new Color(0.055f, 0.065f, 0.075f), 0.18f);
        }

        private Material MakeMaterial(Color color, float metallic)
        {
            Shader shader = Shader.Find("Standard");
            if (shader == null) shader = Shader.Find("Universal Render Pipeline/Lit");
            Material m = new Material(shader);
            m.color = color;
            if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", metallic);
            if (m.HasProperty("_Glossiness")) m.SetFloat("_Glossiness", 0.22f);
            return m;
        }

        private void CreateLighting()
        {
            GameObject lightObject = new GameObject("Arena Light");
            Light light = lightObject.AddComponent<Light>();
            light.type = LightType.Directional;
            light.intensity = 1.05f;
            light.color = new Color(1f, 0.91f, 0.80f);
            light.shadows = LightShadows.None;
            lightObject.transform.rotation = Quaternion.Euler(48f, -28f, 0f);
        }

        private void CreatePlayer()
        {
            playerRoot = new GameObject("Player Rig Root").transform;
            playerRoot.position = new Vector3(0f, 0f, -5.2f);
            characterController = playerRoot.gameObject.AddComponent<CharacterController>();
            characterController.height = 1.75f;
            characterController.radius = 0.22f;
            characterController.center = new Vector3(0f, 0.88f, 0f);
            characterController.skinWidth = 0.025f;
            characterController.stepOffset = 0.18f;
            characterController.minMoveDistance = 0f;

            GameObject cameraObject = new GameObject("Tracked HMD Camera");
            cameraObject.transform.SetParent(playerRoot, false);
            cameraObject.tag = "MainCamera";
            headCamera = cameraObject.AddComponent<Camera>();
            headCamera.nearClipPlane = 0.06f;
            headCamera.farClipPlane = 55f;
            headCamera.fieldOfView = 90f;
            headCamera.stereoTargetEye = StereoTargetEyeMask.Both;
            headCamera.allowHDR = false;
            headCamera.allowMSAA = true;
            headCamera.transform.localPosition = new Vector3(0f, 1.62f, 0f);
            headCamera.transform.localRotation = Quaternion.identity;
            AudioListener listener = cameraObject.AddComponent<AudioListener>();
            listener.enabled = true;

            leftHand = CreateHand("Left Physical Hand", XRNode.LeftHand, new Color(0.12f, 0.65f, 0.95f));
            rightHand = CreateHand("Right Physical Hand", XRNode.RightHand, new Color(1f, 0.55f, 0.12f));
            if (leftHand != null && characterController != null)
                Physics.IgnoreCollision(characterController, leftHand.GetComponent<Collider>(), true);
            if (rightHand != null && characterController != null)
                Physics.IgnoreCollision(characterController, rightHand.GetComponent<Collider>(), true);
        }

        private PhysicalHand CreateHand(string handName, XRNode node, Color handColor)
        {
            GameObject hand = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            hand.name = handName;
            hand.transform.position = playerRoot.position + new Vector3(node == XRNode.LeftHand ? -0.22f : 0.22f, 1.25f, -0.25f);
            hand.transform.localScale = Vector3.one;
            SphereCollider handSphere = hand.GetComponent<SphereCollider>();
            handSphere.radius = 0.07f;
            Renderer handRenderer = hand.GetComponent<Renderer>();
            handRenderer.enabled = false; // The collider is physical; child shapes draw a simple glove.
            Material handMaterial = MakeMaterial(handColor, 0f);
            CreateHandVisual(hand.transform, handMaterial);
            Rigidbody rb = hand.AddComponent<Rigidbody>();
            rb.mass = 0.55f;
            rb.useGravity = false;
            rb.drag = 2.5f;
            rb.angularDrag = 8f;
            rb.interpolation = RigidbodyInterpolation.Interpolate;
            rb.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
            PhysicalHand physicalHand = hand.AddComponent<PhysicalHand>();
            physicalHand.Initialize(node, rb, hand.GetComponent<Collider>(), handColor);
            return physicalHand;
        }

        private void CreateHandVisual(Transform handRoot, Material handMaterial)
        {
            GameObject palm = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            palm.name = "Glove Palm";
            palm.transform.SetParent(handRoot, false);
            palm.transform.localPosition = new Vector3(0f, -0.005f, 0.025f);
            palm.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            palm.transform.localScale = new Vector3(0.095f, 0.028f, 0.11f);
            palm.GetComponent<Renderer>().sharedMaterial = handMaterial;
            Collider palmCollider = palm.GetComponent<Collider>();
            if (palmCollider != null) Destroy(palmCollider);

            for (int i = 0; i < 4; i++)
            {
                GameObject finger = GameObject.CreatePrimitive(PrimitiveType.Capsule);
                finger.name = "Glove Finger";
                finger.transform.SetParent(handRoot, false);
                finger.transform.localPosition = new Vector3((i - 1.5f) * 0.026f, -0.005f, 0.095f);
                finger.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                finger.transform.localScale = new Vector3(0.018f, 0.046f, 0.018f);
                finger.GetComponent<Renderer>().sharedMaterial = handMaterial;
                Collider fingerCollider = finger.GetComponent<Collider>();
                if (fingerCollider != null) Destroy(fingerCollider);
            }

            GameObject thumb = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            thumb.name = "Glove Thumb";
            thumb.transform.SetParent(handRoot, false);
            thumb.transform.localPosition = new Vector3(-0.067f, -0.005f, 0.035f);
            thumb.transform.localRotation = Quaternion.Euler(90f, 0f, -35f);
            thumb.transform.localScale = new Vector3(0.022f, 0.042f, 0.022f);
            thumb.GetComponent<Renderer>().sharedMaterial = handMaterial;
            Collider thumbCollider = thumb.GetComponent<Collider>();
            if (thumbCollider != null) Destroy(thumbCollider);
        }

        private void CreateArena()
        {
            CreateBlock("Arena Floor", new Vector3(0f, -0.15f, 1.3f), new Vector3(22f, 0.3f, 22f), floorMat, true, 0f);
            CreateBlock("Back Wall", new Vector3(0f, 1.8f, 11.8f), new Vector3(22f, 3.6f, 0.35f), wallMat, true, 0f);
            CreateBlock("Left Arena Wall", new Vector3(-10.8f, 1.8f, 1.3f), new Vector3(0.35f, 3.6f, 21f), wallMat, true, 0f);
            CreateBlock("Right Arena Wall", new Vector3(10.8f, 1.8f, 1.3f), new Vector3(0.35f, 3.6f, 21f), wallMat, true, 0f);

            // A limited number of prebuilt chunks are released on impact, then reset.
            CreateDestructibleWall("Front Breakable Barricade", new Vector3(0f, 0f, 2.15f), 7, 2, 0.78f, 0.28f);
            CreateDestructibleWall("Side Breakable Barricade", new Vector3(-4.5f, 0f, 4.9f), 4, 2, 0.78f, 0.28f);

            CreateBlock("Gun Bench Top", new Vector3(0.8f, 0.72f, -2.25f), new Vector3(1.35f, 0.12f, 0.85f), darkMat, true, 0f);
            CreateBlock("Gun Bench Leg A", new Vector3(0.25f, 0.34f, -2.0f), new Vector3(0.12f, 0.7f, 0.12f), trimMat, true, 0f);
            CreateBlock("Gun Bench Leg B", new Vector3(1.35f, 0.34f, -2.0f), new Vector3(0.12f, 0.7f, 0.12f), trimMat, true, 0f);
            CreateBlock("Gun Bench Leg C", new Vector3(0.25f, 0.34f, -2.5f), new Vector3(0.12f, 0.7f, 0.12f), trimMat, true, 0f);
            CreateBlock("Gun Bench Leg D", new Vector3(1.35f, 0.34f, -2.5f), new Vector3(0.12f, 0.7f, 0.12f), trimMat, true, 0f);

            CreateInstructionSign();
        }

        private void CreateInstructionSign()
        {
            GameObject board = GameObject.CreatePrimitive(PrimitiveType.Cube);
            board.name = "Training Instructions Board";
            board.transform.position = new Vector3(0f, 2.4f, -0.15f);
            board.transform.rotation = Quaternion.Euler(0f, 180f, 0f);
            board.transform.localScale = new Vector3(4.4f, 1.25f, 0.12f);
            board.GetComponent<Renderer>().sharedMaterial = darkMat;

            GameObject textObject = new GameObject("Training Instructions");
            textObject.transform.SetParent(board.transform, false);
            textObject.transform.localPosition = new Vector3(0f, 0f, 0.56f);
            textObject.transform.localRotation = Quaternion.identity;
            TextMesh text = textObject.AddComponent<TextMesh>();
            text.text = "PHYSICS: BREAKPOINT\nLEFT STICK: MOVE     RIGHT STICK: SNAP TURN\nGRIP: GRAB / RELEASE     TRIGGER: FIRE\nA / X: RELOAD     BREAK COVER WITH SHOTS OR THROWS";
            text.anchor = TextAnchor.MiddleCenter;
            text.alignment = TextAlignment.Center;
            text.fontSize = 54;
            text.characterSize = 0.035f;
            textObject.transform.localScale = new Vector3(0.22f, 0.72f, 1f);
            text.color = new Color(0.85f, 0.94f, 0.96f);
            Font builtInFont = Resources.GetBuiltinResource<Font>("Arial.ttf");
            if (builtInFont != null) text.font = builtInFont;
            MeshRenderer mr = text.GetComponent<MeshRenderer>();
            if (mr != null) mr.shadowCastingMode = ShadowCastingMode.Off;
        }

        private void CreateDestructibleWall(string wallName, Vector3 origin, int columns, int rows, float cell, float depth)
        {
            GameObject root = new GameObject(wallName);
            BreakableStructure structure = root.AddComponent<BreakableStructure>();
            float width = columns * cell;
            for (int y = 0; y < rows; y++)
            {
                for (int x = 0; x < columns; x++)
                {
                    GameObject piece = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    piece.name = "Breakable Wall Chunk";
                    piece.transform.SetParent(root.transform, true);
                    piece.transform.position = origin + new Vector3((x + 0.5f) * cell - width * 0.5f, (y + 0.5f) * cell + 0.03f, 0f);
                    piece.transform.localScale = new Vector3(cell * 0.97f, cell * 0.97f, depth);
                    piece.GetComponent<Renderer>().sharedMaterial = (y == rows - 1) ? trimMat : wallMat;
                    Rigidbody rb = piece.AddComponent<Rigidbody>();
                    rb.mass = 2.2f;
                    rb.isKinematic = true;
                    rb.interpolation = RigidbodyInterpolation.Interpolate;
                    rb.collisionDetectionMode = CollisionDetectionMode.Discrete;
                    rb.sleepThreshold = 0.03f;
                    DestructiblePiece chunk = piece.AddComponent<DestructiblePiece>();
                    chunk.Initialize(structure, rb);
                    structure.Register(chunk);
                }
            }
        }

        private void CreatePropsAndWeapons()
        {
            CreatePhysicalCrate(new Vector3(-2.2f, 0.45f, 0.0f), 0.8f);
            CreatePhysicalCrate(new Vector3(-2.2f, 1.25f, 0.0f), 0.72f);
            CreatePhysicalCrate(new Vector3(3.0f, 0.45f, 1.1f), 0.9f);
            CreatePhysicalCrate(new Vector3(3.9f, 0.45f, 1.1f), 0.9f);
            CreatePhysicalCrate(new Vector3(3.45f, 1.35f, 1.1f), 0.85f);
            CreateGun(new Vector3(0.72f, 0.86f, -2.25f), Quaternion.identity, "BP-9 Pistol", 12, 27f);
            CreateGun(new Vector3(1.05f, 0.86f, -2.42f), Quaternion.identity, "BP-9 Spare Pistol", 12, 27f);
        }

        private void CreatePhysicalCrate(Vector3 position, float size)
        {
            GameObject crate = GameObject.CreatePrimitive(PrimitiveType.Cube);
            crate.name = "Grabbable Physics Crate";
            crate.transform.position = position;
            crate.transform.localScale = Vector3.one * size;
            crate.GetComponent<Renderer>().sharedMaterial = crateMat;
            Rigidbody rb = crate.AddComponent<Rigidbody>();
            rb.mass = 7f;
            rb.interpolation = RigidbodyInterpolation.Interpolate;
            rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            rb.angularDrag = 0.8f;
        }

        private void CreateGun(Vector3 position, Quaternion rotation, string gunName, int magazine, float damage)
        {
            GameObject gun = new GameObject(gunName);
            gun.transform.position = position;
            gun.transform.rotation = rotation;
            Rigidbody rb = gun.AddComponent<Rigidbody>();
            rb.mass = 1.15f;
            rb.drag = 0.12f;
            rb.angularDrag = 1.0f;
            rb.interpolation = RigidbodyInterpolation.Interpolate;
            rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;

            CreateGunPart(gun.transform, "Grip", new Vector3(0f, -0.08f, -0.02f), new Vector3(0.12f, 0.24f, 0.18f), darkMat);
            CreateGunPart(gun.transform, "Slide", new Vector3(0f, 0.055f, 0.17f), new Vector3(0.16f, 0.12f, 0.48f), wallMat);
            CreateGunPart(gun.transform, "Barrel", new Vector3(0f, 0.055f, 0.43f), new Vector3(0.065f, 0.065f, 0.13f), darkMat);
            CreateGunPart(gun.transform, "Sight", new Vector3(0f, 0.13f, 0.20f), new Vector3(0.045f, 0.035f, 0.07f), trimMat);
            GameObject muzzle = new GameObject("Muzzle");
            muzzle.transform.SetParent(gun.transform, false);
            muzzle.transform.localPosition = new Vector3(0f, 0.055f, 0.52f);
            muzzle.transform.localRotation = Quaternion.identity;
            GunWeapon weapon = gun.AddComponent<GunWeapon>();
            weapon.Initialize(rb, muzzle.transform, magazine, damage, gunName);
        }

        private void CreateGunPart(Transform parent, string name, Vector3 localPosition, Vector3 size, Material material)
        {
            GameObject part = GameObject.CreatePrimitive(PrimitiveType.Cube);
            part.name = name;
            part.transform.SetParent(parent, false);
            part.transform.localPosition = localPosition;
            part.transform.localScale = size;
            part.GetComponent<Renderer>().sharedMaterial = material;
        }

        private void CreateNPCs()
        {
            CreateNPC(new Vector3(-1.7f, 0f, 0.8f), "Hostile 01");
            CreateNPC(new Vector3(2.0f, 0f, 1.15f), "Hostile 02");
            CreateNPC(new Vector3(5.0f, 0f, 0.5f), "Hostile 03");
        }

        private void CreateNPC(Vector3 position, string npcName)
        {
            GameObject npcRoot = new GameObject(npcName);
            NpcController npc = npcRoot.AddComponent<NpcController>();
            npc.Initialize(playerRoot, position);

            Rigidbody pelvis = CreateNpcCapsule(npcRoot.transform, "Pelvis", position + Vector3.up * 0.95f, new Vector3(0.34f, 0.34f, 0.25f), 7f, npc, 90f);
            Rigidbody chest = CreateNpcCapsule(npcRoot.transform, "Chest", position + Vector3.up * 1.43f, new Vector3(0.40f, 0.43f, 0.25f), 8f, npc, 100f);
            Rigidbody head = CreateNpcSphere(npcRoot.transform, "Head", position + Vector3.up * 2.02f, 0.22f, 2.5f, npc, 65f);
            Connect(chest, pelvis, 28f, new Vector3(0f, -0.92f, 0f), new Vector3(0f, 0.88f, 0f));
            Connect(head, chest, 22f, new Vector3(0f, -0.72f, 0f), new Vector3(0f, 0.92f, 0f));
            npc.SetCoreBodies(pelvis, chest);

            Rigidbody leftUpperArm = CreateNpcCapsule(npcRoot.transform, "Left Upper Arm", position + new Vector3(-0.43f, 1.42f, 0f), new Vector3(0.14f, 0.31f, 0.14f), 2.2f, npc, 48f);
            Rigidbody leftForearm = CreateNpcCapsule(npcRoot.transform, "Left Forearm", position + new Vector3(-0.49f, 1.02f, 0f), new Vector3(0.125f, 0.29f, 0.125f), 1.8f, npc, 48f);
            Rigidbody rightUpperArm = CreateNpcCapsule(npcRoot.transform, "Right Upper Arm", position + new Vector3(0.43f, 1.42f, 0f), new Vector3(0.14f, 0.31f, 0.14f), 2.2f, npc, 48f);
            Rigidbody rightForearm = CreateNpcCapsule(npcRoot.transform, "Right Forearm", position + new Vector3(0.49f, 1.02f, 0f), new Vector3(0.125f, 0.29f, 0.125f), 1.8f, npc, 48f);
            Connect(leftUpperArm, chest, 65f, new Vector3(0f, 0.8f, 0f), new Vector3(-0.78f, 0.43f, 0f));
            Connect(leftForearm, leftUpperArm, 72f, new Vector3(0f, 0.68f, 0f), new Vector3(0f, -0.68f, 0f));
            Connect(rightUpperArm, chest, 65f, new Vector3(0f, 0.8f, 0f), new Vector3(0.78f, 0.43f, 0f));
            Connect(rightForearm, rightUpperArm, 72f, new Vector3(0f, 0.68f, 0f), new Vector3(0f, -0.68f, 0f));

            Rigidbody leftThigh = CreateNpcCapsule(npcRoot.transform, "Left Thigh", position + new Vector3(-0.16f, 0.55f, 0f), new Vector3(0.17f, 0.34f, 0.17f), 4f, npc, 62f);
            Rigidbody leftShin = CreateNpcCapsule(npcRoot.transform, "Left Shin", position + new Vector3(-0.16f, 0.18f, 0f), new Vector3(0.135f, 0.31f, 0.135f), 2.5f, npc, 52f);
            Rigidbody rightThigh = CreateNpcCapsule(npcRoot.transform, "Right Thigh", position + new Vector3(0.16f, 0.55f, 0f), new Vector3(0.17f, 0.34f, 0.17f), 4f, npc, 62f);
            Rigidbody rightShin = CreateNpcCapsule(npcRoot.transform, "Right Shin", position + new Vector3(0.16f, 0.18f, 0f), new Vector3(0.135f, 0.31f, 0.135f), 2.5f, npc, 52f);
            Connect(leftThigh, pelvis, 36f, new Vector3(0f, 0.82f, 0f), new Vector3(-0.42f, -0.72f, 0f));
            Connect(leftShin, leftThigh, 68f, new Vector3(0f, 0.72f, 0f), new Vector3(0f, -0.72f, 0f));
            Connect(rightThigh, pelvis, 36f, new Vector3(0f, 0.82f, 0f), new Vector3(0.42f, -0.72f, 0f));
            Connect(rightShin, rightThigh, 68f, new Vector3(0f, 0.72f, 0f), new Vector3(0f, -0.72f, 0f));
        }

        private Rigidbody CreateNpcCapsule(Transform parent, string name, Vector3 position, Vector3 scale, float mass, NpcController npc, float partHealth)
        {
            GameObject part = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            part.name = name;
            part.transform.SetParent(parent, true);
            part.transform.position = position;
            part.transform.localScale = scale;
            part.GetComponent<Renderer>().sharedMaterial = npcMat;
            Rigidbody rb = part.AddComponent<Rigidbody>();
            ConfigureNpcBody(rb, mass);
            NpcBodyPart bodyPart = part.AddComponent<NpcBodyPart>();
            bodyPart.Initialize(npc, rb, partHealth);
            return rb;
        }

        private Rigidbody CreateNpcSphere(Transform parent, string name, Vector3 position, float radius, float mass, NpcController npc, float partHealth)
        {
            GameObject part = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            part.name = name;
            part.transform.SetParent(parent, true);
            part.transform.position = position;
            part.transform.localScale = Vector3.one * radius * 2f;
            part.GetComponent<Renderer>().sharedMaterial = npcMat;
            Rigidbody rb = part.AddComponent<Rigidbody>();
            ConfigureNpcBody(rb, mass);
            NpcBodyPart bodyPart = part.AddComponent<NpcBodyPart>();
            bodyPart.Initialize(npc, rb, partHealth);
            return rb;
        }

        private void ConfigureNpcBody(Rigidbody rb, float mass)
        {
            rb.mass = mass;
            rb.drag = 0.15f;
            rb.angularDrag = 1.7f;
            rb.interpolation = RigidbodyInterpolation.Interpolate;
            rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            rb.solverIterations = 8;
            rb.solverVelocityIterations = 2;
        }

        private void Connect(Rigidbody child, Rigidbody parent, float angleLimit, Vector3 childAnchor, Vector3 parentAnchor)
        {
            ConfigurableJoint joint = child.gameObject.AddComponent<ConfigurableJoint>();
            joint.connectedBody = parent;
            joint.autoConfigureConnectedAnchor = false;
            joint.anchor = childAnchor;
            joint.connectedAnchor = parentAnchor;
            joint.xMotion = ConfigurableJointMotion.Locked;
            joint.yMotion = ConfigurableJointMotion.Locked;
            joint.zMotion = ConfigurableJointMotion.Locked;
            joint.angularXMotion = ConfigurableJointMotion.Limited;
            joint.angularYMotion = ConfigurableJointMotion.Limited;
            joint.angularZMotion = ConfigurableJointMotion.Limited;
            SoftJointLimit low = joint.lowAngularXLimit;
            low.limit = -angleLimit;
            joint.lowAngularXLimit = low;
            SoftJointLimit high = joint.highAngularXLimit;
            high.limit = angleLimit;
            joint.highAngularXLimit = high;
            SoftJointLimit y = joint.angularYLimit;
            y.limit = angleLimit;
            joint.angularYLimit = y;
            SoftJointLimit z = joint.angularZLimit;
            z.limit = angleLimit;
            joint.angularZLimit = z;
            joint.enableCollision = false;
            joint.enablePreprocessing = true;
        }

        private void CreateBlock(string blockName, Vector3 position, Vector3 scale, Material material, bool isStatic, float mass)
        {
            GameObject block = GameObject.CreatePrimitive(PrimitiveType.Cube);
            block.name = blockName;
            block.transform.position = position;
            block.transform.localScale = scale;
            block.GetComponent<Renderer>().sharedMaterial = material;
            if (!isStatic)
            {
                Rigidbody rb = block.AddComponent<Rigidbody>();
                rb.mass = Mathf.Max(0.1f, mass);
                rb.interpolation = RigidbodyInterpolation.Interpolate;
            }
        }

        private void Update()
        {
            if (!initialized || headCamera == null) return;
            RefreshDevices();
            UpdateHeadPose();
            UpdateLocomotion();
            UpdateHands();
        }

        private void RefreshDevices()
        {
            if (!headDevice.isValid) headDevice = InputDevices.GetDeviceAtXRNode(XRNode.Head);
            if (!leftDevice.isValid) leftDevice = InputDevices.GetDeviceAtXRNode(XRNode.LeftHand);
            if (!rightDevice.isValid) rightDevice = InputDevices.GetDeviceAtXRNode(XRNode.RightHand);
        }

        private void UpdateHeadPose()
        {
            if (headDevice.isValid)
            {
                Vector3 pos;
                Quaternion rot;
                if (headDevice.TryGetFeatureValue(CommonUsages.devicePosition, out pos))
                {
                    // Some runtimes expose floor-relative poses, others expose a head-height origin.
                    // Detect a near-zero initial HMD height and add a standing-height offset once.
                    if (!trackingHeightCalibrated)
                    {
                        trackingHeightOffset = pos.y < 0.5f ? 1.62f : 0f;
                        trackingHeightCalibrated = true;
                    }
                    pos.y += trackingHeightOffset;
                    headCamera.transform.localPosition = pos;
                }
                if (headDevice.TryGetFeatureValue(CommonUsages.deviceRotation, out rot))
                    headCamera.transform.localRotation = rot;
            }
            else
            {
                headCamera.transform.localPosition = new Vector3(0f, 1.62f, 0f);
                headCamera.transform.localRotation = Quaternion.identity;
                trackingHeightOffset = 0f;
                trackingHeightCalibrated = false;
            }
        }

        private void UpdateLocomotion()
        {
            Vector2 moveAxis = Vector2.zero;
            Vector2 turnAxis = Vector2.zero;
            if (leftDevice.isValid) leftDevice.TryGetFeatureValue(CommonUsages.primary2DAxis, out moveAxis);
            if (rightDevice.isValid) rightDevice.TryGetFeatureValue(CommonUsages.primary2DAxis, out turnAxis);

            Vector3 forward = headCamera.transform.forward;
            forward.y = 0f;
            if (forward.sqrMagnitude > 0.001f) forward.Normalize();
            Vector3 right = Vector3.Cross(Vector3.up, forward).normalized;
            Vector3 motion = (forward * moveAxis.y + right * moveAxis.x) * moveSpeed;
            motion = Vector3.ClampMagnitude(motion, moveSpeed);
            characterController.Move(motion * Time.deltaTime);

            turnTimer -= Time.deltaTime;
            if (turnTimer <= 0f && Mathf.Abs(turnAxis.x) > 0.72f)
            {
                float turn = Mathf.Sign(turnAxis.x) * snapTurnDegrees;
                playerRoot.Rotate(0f, turn, 0f, Space.World);
                turnTimer = snapTurnCooldown;
            }
        }

        private void UpdateHands()
        {
            UpdateHand(leftHand, leftDevice, false);
            UpdateHand(rightHand, rightDevice, true);
        }

        private void UpdateHand(PhysicalHand hand, InputDevice device, bool isRight)
        {
            if (hand == null) return;
            Vector3 localPos = new Vector3(isRight ? 0.25f : -0.25f, 1.25f, 0.25f);
            Quaternion localRot = Quaternion.identity;
            float grip = 0f;
            float trigger = 0f;
            bool reload = false;
            if (device.isValid)
            {
                device.TryGetFeatureValue(CommonUsages.devicePosition, out localPos);
                device.TryGetFeatureValue(CommonUsages.deviceRotation, out localRot);
                device.TryGetFeatureValue(CommonUsages.grip, out grip);
                device.TryGetFeatureValue(CommonUsages.trigger, out trigger);
                bool button = false;
                if (device.TryGetFeatureValue(CommonUsages.primaryButton, out button) && button) reload = true;
            }
            else
            {
                Vector3 fallback = headCamera.transform.position + headCamera.transform.right * (isRight ? 0.28f : -0.28f) - headCamera.transform.forward * 0.38f - Vector3.up * 0.25f;
                localPos = playerRoot.InverseTransformPoint(fallback);
                localRot = Quaternion.identity;
            }
            localPos.y += trackingHeightOffset;
            Vector3 worldPos = playerRoot.TransformPoint(localPos);
            Quaternion worldRot = playerRoot.rotation * localRot;
            hand.SetTrackedPose(worldPos, worldRot);
            hand.ProcessInput(grip, trigger, reload);
        }

        public Transform PlayerRoot => playerRoot;
        public Camera HeadCamera => headCamera;
    }
}
