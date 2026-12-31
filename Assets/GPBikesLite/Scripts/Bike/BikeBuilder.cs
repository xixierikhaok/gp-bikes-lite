using UnityEngine;

namespace GPBikesLite
{
    public class BikeModel
    {
        public GameObject Root;
        public Transform Chassis;      // visual roll/pitch applied here
        public Transform FrontWheelSpin;
        public Transform RearWheelSpin;
        public Transform SteerGroup;   // forks + front wheel steering
        public Transform RiderPivot;   // hang-off translation
        public Transform HeadPivot;
        public GameObject Helmet;
        public LiveryDefinition Livery;
    }

    /// <summary>
    /// Procedural MotoGP prototype (Valencia-test aero bike by default):
    /// long nose, ground-effect-ish side fairings, stacked front winglets,
    /// tail winglets, upswept tail, under-tail exhaust, gold inverted forks,
    /// lathe-profile tyres, brake discs, and an articulated-look rider.
    /// Built entirely from Unity primitives + generated meshes/materials.
    /// Bike local axes: +Z forward, +Y up, +X right. Ground contact at y=0.
    /// </summary>
    public static class BikeBuilder
    {
        static GameObject Prim(PrimitiveType type, Transform parent, Vector3 pos, Vector3 scale, Quaternion rot, Material mat, string name)
        {
            GameObject go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localRotation = rot;
            go.transform.localScale = scale;
            var mr = go.GetComponent<MeshRenderer>();
            if (mat != null) mr.sharedMaterial = mat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            mr.receiveShadows = true;
            var col = go.GetComponent<Collider>();
            if (col != null) Object.Destroy(col);
            return go;
        }

        static Quaternion E(float x, float y, float z) => Quaternion.Euler(x, y, z);

        static GameObject Limb(Transform parent, Vector3 from, Vector3 to, float radius, Material mat, string name)
        {
            Vector3 mid = (from + to) * 0.5f;
            Vector3 dir = to - from;
            float len = dir.magnitude;
            Quaternion rot = Quaternion.FromToRotation(Vector3.up, dir.normalized);
            return Prim(PrimitiveType.Cylinder, parent, mid, new Vector3(radius * 2f, len, radius * 2f), rot, mat, name);
        }

        static GameObject Ball(Transform parent, Vector3 pos, Vector3 scale, Material mat, string name)
        {
            return Prim(PrimitiveType.Sphere, parent, pos, scale, Quaternion.identity, mat, name);
        }

        static GameObject Box(Transform parent, Vector3 pos, Vector3 scale, Quaternion rot, Material mat, string name)
        {
            return Prim(PrimitiveType.Cube, parent, pos, scale, rot, mat, name);
        }

        /// <summary>Lathe tyre profile revolved around X (axle) axis.</summary>
        static GameObject Tyre(Transform parent, float radius, float width, Material mat)
        {
            var mb = new MeshBuilder();
            float[] profR = { 0.60f, 0.78f, 0.93f, 0.99f, 1.0f, 0.99f, 0.93f, 0.78f, 0.60f };
            float[] profX = { -0.50f, -0.52f, -0.42f, -0.18f, 0f, 0.18f, 0.42f, 0.52f, 0.50f };
            int seg = 28;
            Color c = Color.white;
            for (int i = 0; i < profR.Length - 1; i++)
            {
                for (int s = 0; s < seg; s++)
                {
                    float a0 = s * Mathf.PI * 2f / seg, a1 = (s + 1) * Mathf.PI * 2f / seg;
                    Vector3 P(float ang, int pi) => new Vector3(profX[pi] * width, Mathf.Cos(ang) * profR[pi] * radius, Mathf.Sin(ang) * profR[pi] * radius);
                    mb.AddQuad(P(a0, i), P(a1, i), P(a1, i + 1), P(a0, i + 1), c);
                }
            }
            var go = mb.Build("Tyre", mat, parent);
            go.transform.localPosition = Vector3.zero;
            return go;
        }

        static Transform MakeWheel(Transform parent, float radius, float width, bool rear, Material tireMat, Material rimMat, Material discMat, Material accentMat, string name)
        {
            GameObject spinGO = new GameObject(name + "Spin");
            spinGO.transform.SetParent(parent, false);
            Tyre(spinGO.transform, radius, width, tireMat);
            // rim barrel
            Prim(PrimitiveType.Cylinder, spinGO.transform, Vector3.zero,
                new Vector3(radius * 1.18f, width * 0.72f, radius * 1.18f), E(0, 0, 90), rimMat, "Rim");
            // hub
            Prim(PrimitiveType.Cylinder, spinGO.transform, Vector3.zero,
                new Vector3(radius * 0.34f, width * 1.05f, radius * 0.34f), E(0, 0, 90), rimMat, "Hub");
            // 5 spokes
            for (int i = 0; i < 5; i++)
            {
                float a = i * Mathf.PI * 2f / 5f;
                Vector3 mid = new Vector3(0, Mathf.Cos(a) * radius * 0.36f, Mathf.Sin(a) * radius * 0.36f);
                Box(spinGO.transform, mid, new Vector3(width * 0.42f, radius * 0.62f, radius * 0.10f),
                    E(Mathf.Rad2Deg * a, 0, 0), rimMat, "Spoke");
            }
            // brake discs
            float discR = radius * 0.92f;
            if (!rear)
            {
                foreach (float sx in new[] { -1f, 1f })
                    Prim(PrimitiveType.Cylinder, spinGO.transform, new Vector3(sx * width * 0.52f, 0, 0),
                        new Vector3(discR, 0.018f, discR), E(0, 0, 90), discMat, "BrakeDisc");
            }
            else
            {
                Prim(PrimitiveType.Cylinder, spinGO.transform, new Vector3(-width * 0.52f, 0, 0),
                    new Vector3(discR, 0.016f, discR), E(0, 0, 90), discMat, "BrakeDisc");
                // rear sprocket accent
                Prim(PrimitiveType.Cylinder, spinGO.transform, new Vector3(width * 0.40f, 0, 0),
                    new Vector3(radius * 0.42f, 0.02f, radius * 0.42f), E(0, 0, 90), accentMat, "Sprocket");
            }
            return spinGO.transform;
        }

        static void NumberPlate(Transform parent, Vector3 pos, Quaternion rot, string number, Color plateCol, Color textCol)
        {
            Box(parent, pos, new Vector3(0.34f, 0.30f, 0.015f), rot, TextureFactory.StdMat(plateCol, 0.4f), "NumberPlate");
            GameObject tg = new GameObject("NumberText");
            tg.transform.SetParent(parent, false);
            tg.transform.localPosition = pos;
            tg.transform.localRotation = rot;
            // offset outwards along plate normal (+Z local of plate)
            tg.transform.localPosition += rot * new Vector3(0, 0, 0.012f);
            TextMesh tm = tg.AddComponent<TextMesh>();
            tm.text = number;
            tm.fontSize = 80;
            tm.characterSize = 0.20f; // world-space glyph height (m)
            tm.anchor = TextAnchor.MiddleCenter;
            tm.alignment = TextAlignment.Center;
            tm.color = textCol;
            tm.font = Resources.GetBuiltinResource<Font>("Arial.ttf");
        }

        public static BikeModel Build(LiveryDefinition liv, Transform parent)
        {
            var model = new BikeModel { Livery = liv };
            GameObject root = new GameObject("Bike_" + liv.Name);
            root.transform.SetParent(parent, false);
            model.Root = root;

            GameObject chassisGO = new GameObject("Chassis");
            chassisGO.transform.SetParent(root.transform, false);
            model.Chassis = chassisGO.transform;
            Transform ch = model.Chassis;

            // ---------- materials ----------
            Texture2D camo = liv.Camo ? TextureFactory.CamoTexture() : null;
            Material matPrimary = TextureFactory.StdMat(liv.Primary, 0.32f, 0.08f, camo);
            Material matSecondary = TextureFactory.StdMat(liv.Secondary, 0.45f, 0.15f);
            Material matAccent = TextureFactory.StdMat(liv.Accent, 0.35f, 0.1f);
            Material matCarbon = TextureFactory.StdMat(liv.Carbon, 0.42f, 0.35f);
            Material matBlack = TextureFactory.StdMat(new Color(0.09f, 0.09f, 0.10f), 0.8f);
            Material matTyre = TextureFactory.StdMat(new Color(0.07f, 0.07f, 0.075f), 0.98f);
            Material matRim = TextureFactory.StdMat(new Color(0.55f, 0.56f, 0.58f), 0.3f, 0.9f);
            Material matDisc = TextureFactory.StdMat(new Color(0.72f, 0.73f, 0.75f), 0.28f, 0.95f);
            Material matGold = TextureFactory.StdMat(new Color(0.85f, 0.62f, 0.18f), 0.25f, 0.9f);
            Material matAlu = TextureFactory.StdMat(new Color(0.62f, 0.64f, 0.67f), 0.35f, 0.85f);
            Material matEngine = TextureFactory.StdMat(new Color(0.22f, 0.22f, 0.24f), 0.45f, 0.7f);
            Material matExhaust = TextureFactory.StdMat(new Color(0.45f, 0.38f, 0.30f), 0.3f, 0.9f);
            Material matScreen = TextureFactory.StdMat(new Color(0.10f, 0.22f, 0.38f, 0.42f), 0.08f, 0.2f);
            matScreen.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
            matScreen.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            matScreen.SetInt("_ZWrite", 0);
            matScreen.renderQueue = 3000;
            Material matSuit = TextureFactory.StdMat(liv.Suit, 0.62f);
            Material matHelmet = TextureFactory.StdMat(liv.Helmet, 0.22f, 0.1f);
            Material matBoot = TextureFactory.StdMat(new Color(0.08f, 0.08f, 0.09f), 0.5f);
            Material matGlove = matBoot;
            Material matVisor = TextureFactory.StdMat(new Color(0.05f, 0.08f, 0.14f), 0.05f, 0.4f);
            Material matRed = TextureFactory.StdMat(new Color(0.8f, 0.08f, 0.08f), 0.4f);

            float frontR = 0.315f, rearR = 0.31f;
            float frontZ = 0.72f, rearZ = -0.72f;

            // ---------- bodywork ----------
            // long nose cone (apex forward, slightly down)
            Prim(PrimitiveType.Cone, ch, new Vector3(0, 0.74f, 0.58f), new Vector3(0.34f, 1.02f, 0.46f), E(97, 0, 0), matPrimary, "NoseCone");
            // upper fairing bubble
            Ball(ch, new Vector3(0, 0.80f, 0.34f), new Vector3(0.44f, 0.46f, 0.92f), matPrimary, "UpperFairing");
            // side fairing pods (ground-effect style bulges)
            foreach (float sx in new[] { -1f, 1f })
            {
                Ball(ch, new Vector3(sx * 0.10f, 0.62f, 0.16f), new Vector3(0.30f, 0.46f, 0.95f), matPrimary, "SideFairing");
                // radiator shroud intake (dark slash)
                Box(ch, new Vector3(sx * 0.215f, 0.66f, 0.30f), new Vector3(0.03f, 0.18f, 0.42f), E(0, sx * -18, 0), matCarbon, "Intake");
                // belly / lower side accent stripe
                Ball(ch, new Vector3(sx * 0.13f, 0.40f, -0.05f), new Vector3(0.26f, 0.30f, 0.85f), matSecondary, "LowerFairing");
            }
            // belly pan
            Ball(ch, new Vector3(0, 0.34f, 0.02f), new Vector3(0.46f, 0.28f, 1.00f), matCarbon, "BellyPan");
            // fuel tank + pad
            Ball(ch, new Vector3(0, 0.92f, -0.10f), new Vector3(0.44f, 0.34f, 0.78f), matPrimary, "Tank");
            Box(ch, new Vector3(0, 1.06f, -0.16f), new Vector3(0.26f, 0.06f, 0.42f), E(-6, 0, 0), matBlack, "TankPad");
            // seat + upswept tail
            Box(ch, new Vector3(0, 1.00f, -0.52f), new Vector3(0.30f, 0.07f, 0.46f), E(-4, 0, 0), matBlack, "Seat");
            Ball(ch, new Vector3(0, 0.97f, -0.74f), new Vector3(0.34f, 0.30f, 0.88f), matPrimary, "Tail");
            Prim(PrimitiveType.Cone, ch, new Vector3(0, 1.05f, -0.98f), new Vector3(0.26f, 0.62f, 0.34f), E(-96, 0, 0), matPrimary, "TailTip");
            // tail light
            Box(ch, new Vector3(0, 1.10f, -1.10f), new Vector3(0.16f, 0.05f, 0.03f), E(-20, 0, 0),
                TextureFactory.StdMat(new Color(1f, 0.05f, 0.05f), 0.2f), "TailLight");
            // windscreen (tinted bubble screen)
            Box(ch, new Vector3(0, 1.08f, 0.46f), new Vector3(0.30f, 0.44f, 0.025f), E(38, 0, 0), matScreen, "Screen");

            // stacked front winglets + endplates (Valencia aero test signature)
            foreach (float sx in new[] { -1f, 1f })
            {
                Box(ch, new Vector3(sx * 0.30f, 0.82f, 0.60f), new Vector3(0.34f, 0.022f, 0.20f), E(-8, sx * 14, sx * -6), matCarbon, "WingletUpper");
                Box(ch, new Vector3(sx * 0.28f, 0.68f, 0.62f), new Vector3(0.30f, 0.020f, 0.17f), E(-10, sx * 16, sx * -6), matCarbon, "WingletLower");
                Box(ch, new Vector3(sx * 0.45f, 0.76f, 0.58f), new Vector3(0.018f, 0.17f, 0.20f), E(0, sx * 14, 0), matAccent, "WingEndplate");
                // rear tail winglets
                Box(ch, new Vector3(sx * 0.24f, 1.03f, -0.92f), new Vector3(0.20f, 0.018f, 0.16f), E(-14, sx * -10, sx * 8), matCarbon, "TailWinglet");
            }

            // engine / frame / exhaust
            Box(ch, new Vector3(0, 0.44f, -0.04f), new Vector3(0.38f, 0.36f, 0.58f), Quaternion.identity, matEngine, "Engine");
            foreach (float sx in new[] { -1f, 1f })
            {
                Box(ch, new Vector3(sx * 0.13f, 0.78f, 0.10f), new Vector3(0.06f, 0.10f, 0.78f), E(-16, 0, 0), matAlu, "FrameSpar");
                // swingarm
                Box(ch, new Vector3(sx * 0.11f, 0.36f, -0.48f), new Vector3(0.055f, 0.11f, 0.62f), E(4, 0, 0), matCarbon, "Swingarm");
                // headers
                Limb(ch, new Vector3(sx * 0.14f, 0.52f, 0.18f), new Vector3(sx * 0.17f, 0.34f, -0.18f), 0.032f, matExhaust, "Header");
            }
            // under-tail muffler + carbon tip
            Prim(PrimitiveType.Cylinder, ch, new Vector3(0.07f, 0.74f, -0.88f), new Vector3(0.15f, 0.52f, 0.15f), E(84, 0, 0), matExhaust, "Muffler");
            Prim(PrimitiveType.Cylinder, ch, new Vector3(0.07f, 0.80f, -1.12f), new Vector3(0.12f, 0.10f, 0.12f), E(84, 0, 0), matCarbon, "MufflerTip");
            // radiator
            Box(ch, new Vector3(0, 0.58f, 0.30f), new Vector3(0.36f, 0.30f, 0.06f), E(18, 0, 0), matBlack, "Radiator");
            // dash
            Box(ch, new Vector3(0, 1.03f, 0.34f), new Vector3(0.16f, 0.03f, 0.11f), E(32, 0, 0), matBlack, "Dash");

            // number plates (tail sides + front)
            NumberPlate(ch, new Vector3(-0.185f, 0.97f, -0.74f), E(0, -90, 0), liv.Number, liv.Secondary, liv.Accent);
            NumberPlate(ch, new Vector3(0.185f, 0.97f, -0.74f), E(0, 90, 0), liv.Number, liv.Secondary, liv.Accent);
            NumberPlate(ch, new Vector3(0, 0.88f, 0.66f), E(-24, 0, 0), liv.Number, liv.Accent, liv.Primary);

            // ---------- front steering assembly ----------
            GameObject rakeGO = new GameObject("Rake");
            rakeGO.transform.SetParent(ch, false);
            rakeGO.transform.localPosition = new Vector3(0, 0.98f, 0.50f);
            rakeGO.transform.localRotation = E(-24, 0, 0); // fork rake
            Transform rake = rakeGO.transform;

            GameObject steerGO = new GameObject("Steer");
            steerGO.transform.SetParent(rake, false);
            model.SteerGroup = steerGO.transform;
            Transform steer = model.SteerGroup;

            foreach (float sx in new[] { -1f, 1f })
            {
                // gold fork leg from triple down to axle (local -Y is down-fork)
                Prim(PrimitiveType.Cylinder, steer, new Vector3(sx * 0.085f, -0.34f, 0), new Vector3(0.055f, 0.72f, 0.055f), Quaternion.identity, matGold, "ForkLeg");
                Prim(PrimitiveType.Cylinder, steer, new Vector3(sx * 0.085f, -0.58f, 0), new Vector3(0.045f, 0.22f, 0.045f), Quaternion.identity, matAlu, "ForkLower");
                // caliper
                Box(steer, new Vector3(sx * 0.11f, -0.55f, -0.06f), new Vector3(0.05f, 0.16f, 0.10f), Quaternion.identity, matGold, "Caliper");
            }
            // triple clamps
            Box(steer, new Vector3(0, 0.02f, 0), new Vector3(0.26f, 0.05f, 0.10f), Quaternion.identity, matAlu, "TripleTop");
            Box(steer, new Vector3(0, -0.22f, 0), new Vector3(0.24f, 0.05f, 0.09f), Quaternion.identity, matAlu, "TripleBottom");
            // handlebar + grips + lever hints
            Prim(PrimitiveType.Cylinder, steer, new Vector3(0, 0.10f, -0.03f), new Vector3(0.035f, 0.52f, 0.035f), E(0, 0, 90), matCarbon, "Handlebar");
            foreach (float sx in new[] { -1f, 1f })
                Prim(PrimitiveType.Cylinder, steer, new Vector3(sx * 0.27f, 0.10f, -0.03f), new Vector3(0.05f, 0.12f, 0.05f), E(0, 0, 90), matBlack, "Grip");
            // front fender over wheel (steers with fork)
            Box(steer, new Vector3(0, -0.33f, 0.10f), new Vector3(0.17f, 0.025f, 0.52f), E(10, 0, 0), matPrimary, "FrontFender");

            Transform frontSpin = MakeWheel(steer, frontR, 0.125f, false, matTyre, matRim, matDisc, matAccent, "FrontWheel");
            frontSpin.localPosition = new Vector3(0, -0.66f, 0);
            model.FrontWheelSpin = frontSpin;

            // ---------- rear wheel ----------
            Transform rearSpin = MakeWheel(ch, rearR, 0.185f, true, matTyre, matRim, matDisc, matAccent, "RearWheel");
            rearSpin.localPosition = new Vector3(0, rearR, rearZ);
            model.RearWheelSpin = rearSpin;
            // rear hugger
            Box(ch, new Vector3(0, rearR + 0.30f, rearZ + 0.05f), new Vector3(0.20f, 0.025f, 0.55f), E(-14, 0, 0), matCarbon, "RearHugger");
            // chain run (left)
            Box(ch, new Vector3(-0.13f, 0.40f, rearZ + 0.28f), new Vector3(0.025f, 0.045f, 0.55f), E(3, 0, 0), matBlack, "Chain");

            // ---------- rider ----------
            GameObject riderGO = new GameObject("Rider");
            riderGO.transform.SetParent(ch, false);
            riderGO.transform.localPosition = new Vector3(0, 1.0f, -0.34f); // hips pivot
            model.RiderPivot = riderGO.transform;
            Transform rp = model.RiderPivot;

            // joint positions relative to hips
            Vector3 hips = Vector3.zero;
            Vector3 chest = new Vector3(0, 0.24f, 0.36f);
            Vector3 shoulderL = new Vector3(-0.17f, 0.22f, 0.34f);
            Vector3 shoulderR = new Vector3(0.17f, 0.22f, 0.34f);
            Vector3 elbowL = new Vector3(-0.33f, 0.02f, 0.52f);
            Vector3 elbowR = new Vector3(0.33f, 0.02f, 0.52f);
            Vector3 handL = new Vector3(-0.26f, 0.06f, 0.78f);
            Vector3 handR = new Vector3(0.26f, 0.06f, 0.78f);
            Vector3 kneeL = new Vector3(-0.30f, -0.30f, 0.34f);
            Vector3 kneeR = new Vector3(0.30f, -0.30f, 0.34f);
            Vector3 footL = new Vector3(-0.19f, -0.54f, 0.06f);
            Vector3 footR = new Vector3(0.19f, -0.54f, 0.06f);

            // torso (hips->chest) + chest plate + aero hump
            Limb(rp, hips, chest, 0.155f, matSuit, "Torso");
            Ball(rp, chest, new Vector3(0.42f, 0.34f, 0.34f), matSuit, "Chest");
            Ball(rp, new Vector3(0, 0.34f, 0.18f), new Vector3(0.20f, 0.16f, 0.42f), matAccent, "AeroHump");
            // pelvis in seat
            Ball(rp, new Vector3(0, -0.02f, -0.04f), new Vector3(0.36f, 0.26f, 0.34f), matSuit, "Pelvis");

            // arms
            Limb(rp, shoulderL, elbowL, 0.058f, matSuit, "UpperArmL");
            Limb(rp, elbowL, handL, 0.050f, matSuit, "ForearmL");
            Limb(rp, shoulderR, elbowR, 0.058f, matSuit, "UpperArmR");
            Limb(rp, elbowR, handR, 0.050f, matSuit, "ForearmR");
            Ball(rp, handL, new Vector3(0.11f, 0.09f, 0.13f), matGlove, "GloveL");
            Ball(rp, handR, new Vector3(0.11f, 0.09f, 0.13f), matGlove, "GloveR");
            Ball(rp, elbowL, new Vector3(0.10f, 0.08f, 0.10f), matAccent, "ElbowSliderL");
            Ball(rp, elbowR, new Vector3(0.10f, 0.08f, 0.10f), matAccent, "ElbowSliderR");

            // legs
            Limb(rp, new Vector3(-0.11f, -0.02f, 0), kneeL, 0.078f, matSuit, "ThighL");
            Limb(rp, kneeL, footL, 0.062f, matSuit, "ShinL");
            Limb(rp, new Vector3(0.11f, -0.02f, 0), kneeR, 0.078f, matSuit, "ThighR");
            Limb(rp, kneeR, footR, 0.062f, matSuit, "ShinR");
            Ball(rp, kneeL, new Vector3(0.13f, 0.11f, 0.13f), matAccent, "KneeSliderL");
            Ball(rp, kneeR, new Vector3(0.13f, 0.11f, 0.13f), matAccent, "KneeSliderR");
            Box(rp, footL + new Vector3(0, -0.02f, 0.09f), new Vector3(0.10f, 0.08f, 0.30f), Quaternion.identity, matBoot, "BootL");
            Box(rp, footR + new Vector3(0, -0.02f, 0.09f), new Vector3(0.10f, 0.08f, 0.30f), Quaternion.identity, matBoot, "BootR");

            // head / helmet on its own pivot (look into corner)
            GameObject headGO = new GameObject("Head");
            headGO.transform.SetParent(rp, false);
            headGO.transform.localPosition = new Vector3(0, 0.30f, 0.44f);
            model.HeadPivot = headGO.transform;
            Transform hp = model.HeadPivot;
            GameObject helmet = Ball(hp, new Vector3(0, 0.09f, 0.03f), new Vector3(0.27f, 0.30f, 0.32f), matHelmet, "Helmet");
            model.Helmet = helmet;
            Box(hp, new Vector3(0, 0.10f, 0.175f), new Vector3(0.21f, 0.075f, 0.045f), E(12, 0, 0), matVisor, "Visor");
            Box(hp, new Vector3(0, 0.235f, 0.02f), new Vector3(0.07f, 0.03f, 0.30f), E(-8, 0, 0), matAccent, "HelmetStripe");
            Box(hp, new Vector3(0, 0.16f, -0.15f), new Vector3(0.16f, 0.10f, 0.06f), E(24, 0, 0), matHelmet, "HelmetSpoiler");

            return model;
        }
    }
}
