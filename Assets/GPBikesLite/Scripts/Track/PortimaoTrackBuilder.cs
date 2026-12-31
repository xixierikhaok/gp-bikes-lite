using System.Collections.Generic;
using UnityEngine;

namespace GPBikesLite
{
    /// <summary>
    /// Builds the full Portimao environment at runtime from TrackSurface samples:
    /// asphalt ribbon (18m main straight / 15m elsewhere), run-off, red-white kerbs
    /// on corners, gravel traps, start line + grid, rolling Algarve terrain that is
    /// cut/flattened near the track, pit building, grandstand, start gantry,
    /// floodlights, tyre stacks, advertising boards, trees and distant hills/sea.
    /// No external assets - everything is generated geometry.
    /// </summary>
    public class PortimaoTrackBuilder : MonoBehaviour
    {
        TrackSurface track;
        Transform root;

        public void Build(TrackSurface trackSurface)
        {
            track = trackSurface;
            root = new GameObject("Portimao").transform;
            root.SetParent(transform);

            BuildRibbons();
            BuildStartLine();
            BuildTerrain();
            BuildScenery();
            BuildSkyAndLights();
        }

        // ---------- ribbons ----------
        void Ribbon(string name, float halfWidthExtra, float yOff, float widthScale, Material mat, bool kerbPattern = false, float gravelBoostAtCorners = 0f)
        {
            var mb = new MeshBuilder();
            int n = track.Count;
            int stepSamples = 2; // every ~7.6 m
            for (int idx = 0; idx < n; idx += stepSamples)
            {
                int i0 = idx;
                int i1 = (idx + stepSamples) % n;
                var a = track.Samples[i0];
                var b = track.Samples[i1];
                float wA = a.width * 0.5f * widthScale + halfWidthExtra;
                float wB = b.width * 0.5f * widthScale + halfWidthExtra;
                if (gravelBoostAtCorners > 0f)
                {
                    wA += Mathf.Clamp(Mathf.Abs(a.signedCurvature) * 900f, 0f, gravelBoostAtCorners);
                    wB += Mathf.Clamp(Mathf.Abs(b.signedCurvature) * 900f, 0f, gravelBoostAtCorners);
                }
                Vector3 aL = a.position - a.lateral * wA; aL.y += a.banking * (-wA) + yOff;
                Vector3 aR = a.position + a.lateral * wA; aR.y += a.banking * (wA) + yOff;
                Vector3 bL = b.position - b.lateral * wB; bL.y += b.banking * (-wB) + yOff;
                Vector3 bR = b.position + b.lateral * wB; bR.y += b.banking * (wB) + yOff;

                float uDistA = a.distance / 7.6f;
                float uDistB = b.distance / 7.6f;
                if (kerbPattern)
                {
                    // separate quads per side with alternating red/white (vertex colours via two ribbons drawn by caller flags)
                    mb.AddQuadUV(aL, aR, bR, bL, Color.white,
                        new Vector2(0, uDistA), new Vector2(1, uDistA), new Vector2(1, uDistB), new Vector2(0, uDistB));
                }
                else if (mat != null && mat.mainTexture != null && name == "Asphalt")
                {
                    mb.AddQuadUV(aL, aR, bR, bL, Color.white,
                        new Vector2(0, a.distance / 8f), new Vector2(1, a.distance / 8f),
                        new Vector2(1, b.distance / 8f), new Vector2(0, b.distance / 8f));
                }
                else
                {
                    mb.AddQuad(aL, aR, bR, bL, Color.white);
                }
            }
            var go = mb.Build(name, mat, root);
            go.isStatic = true;
        }

        void KerbRibbon(string name, float sideSign, Material mat)
        {
            var mb = new MeshBuilder();
            int n = track.Count;
            int stepSamples = 2;
            Color red = new Color(0.85f, 0.08f, 0.08f, 1f);
            Color white = new Color(0.95f, 0.95f, 0.93f, 1f);
            for (int idx = 0; idx < n; idx += stepSamples)
            {
                int i1 = (idx + stepSamples) % n;
                var a = track.Samples[idx];
                var b = track.Samples[i1];
                float curvAmt = Mathf.Abs(a.signedCurvature) + Mathf.Abs(b.signedCurvature);
                if (curvAmt < 0.004f) continue; // kerbs mainly in corners
                float wA = a.width * 0.5f, wB = b.width * 0.5f;
                float kw = 1.1f;
                Vector3 a0 = a.position + a.lateral * (sideSign * wA); a0.y += a.banking * (sideSign * wA) + 0.03f;
                Vector3 a1 = a.position + a.lateral * (sideSign * (wA + kw)); a1.y += a.banking * (sideSign * (wA + kw)) + 0.035f;
                Vector3 b0 = b.position + b.lateral * (sideSign * wB); b0.y += b.banking * (sideSign * wB) + 0.03f;
                Vector3 b1 = b.position + b.lateral * (sideSign * (wB + kw)); b1.y += b.banking * (sideSign * (wB + kw)) + 0.035f;
                bool isRed = ((idx / stepSamples) % 2) == 0;
                Color c = isRed ? red : white;
                if (sideSign > 0) mb.AddQuad(a0, a1, b1, b0, c);
                else mb.AddQuad(a1, a0, b0, b1, c);
            }
            var go = mb.Build(name, mat, root);
            go.isStatic = true;
        }

        void BuildRibbons()
        {
            // run-off (light concrete/tan) underneath, wider
            var runoffMat = TextureFactory.StdMat(new Color(0.62f, 0.60f, 0.55f), 0.95f, 0f,
                TextureFactory.NoiseTexture(128, new Color(0.62f, 0.60f, 0.55f), new[] { new Color(0.55f, 0.53f, 0.48f), new Color(0.70f, 0.68f, 0.62f) }, 900, 5));
            Ribbon("Runoff", 7f, -0.06f, 1f, runoffMat);

            // gravel traps: outside of heavy corners (extra width on outside only approximated by wide tan ring segments)
            var gravelMat = TextureFactory.StdMat(new Color(0.72f, 0.63f, 0.45f), 1f, 0f,
                TextureFactory.NoiseTexture(128, new Color(0.72f, 0.63f, 0.45f), new[] { new Color(0.60f, 0.51f, 0.36f), new Color(0.82f, 0.73f, 0.54f) }, 1600, 9));
            BuildGravelTraps(gravelMat);

            // asphalt
            var asphaltMat = TextureFactory.StdMat(Color.white, 0.92f, 0f, TextureFactory.AsphaltTexture());
            asphaltMat.mainTexture.wrapMode = TextureWrapMode.Repeat;
            Ribbon("Asphalt", 0f, 0.02f, 1f, asphaltMat);

            var kerbMat = TextureFactory.StdMat(Color.white, 0.7f, 0f, null, true);
            KerbRibbon("KerbLeft", -1f, kerbMat);
            KerbRibbon("KerbRight", 1f, kerbMat);
        }

        void BuildGravelTraps(Material gravelMat)
        {
            // Where |curvature| is high, lay a tan strip just outside the edge on the outside of the corner.
            var mb = new MeshBuilder();
            int n = track.Count;
            for (int idx = 0; idx < n; idx += 2)
            {
                int i1 = (idx + 2) % n;
                var a = track.Samples[idx]; var b = track.Samples[i1];
                float curv = a.signedCurvature;
                if (Mathf.Abs(curv) < 0.012f) continue;
                float outsideSign = curv > 0 ? -1f : 1f; // right turn -> gravel on left/outside
                float wA = a.width * 0.5f + 1.2f, wB = b.width * 0.5f + 1.2f;
                float gwA = wA + 5f, gwB = wB + 5f;
                Vector3 a0 = a.position + a.lateral * (outsideSign * wA); a0.y += a.banking * (outsideSign * wA) + 0.015f;
                Vector3 a1 = a.position + a.lateral * (outsideSign * gwA); a1.y += a.banking * (outsideSign * gwA) + 0.01f;
                Vector3 b0 = b.position + b.lateral * (outsideSign * wB); b0.y += b.banking * (outsideSign * wB) + 0.015f;
                Vector3 b1 = b.position + b.lateral * (outsideSign * gwB); b1.y += b.banking * (outsideSign * gwB) + 0.01f;
                if (outsideSign > 0) mb.AddQuad(a0, a1, b1, b0, Color.white);
                else mb.AddQuad(a1, a0, b0, b1, Color.white);
            }
            var go = mb.Build("GravelTraps", gravelMat, root);
            go.isStatic = true;
        }

        void BuildStartLine()
        {
            float s = track.StartS;
            Vector3 tangent, lateral;
            Vector3 pos = track.PositionAt(s, 0f, out tangent, out lateral);
            Quaternion rot = Quaternion.LookRotation(tangent, Vector3.up);

            var lineMat = TextureFactory.StdMat(Color.white, 0.8f, 0f, TextureFactory.CheckerTexture(10));
            GameObject line = GameObject.CreatePrimitive(PrimitiveType.Plane);
            line.name = "StartLine";
            line.transform.SetParent(root);
            float w = 18f;
            line.transform.position = pos + Vector3.up * 0.05f;
            line.transform.rotation = rot;
            line.transform.localScale = new Vector3(w / 10f, 1f, 2.2f / 10f);
            line.GetComponent<MeshRenderer>().sharedMaterial = lineMat;
            line.isStatic = true;

            // grid slots behind the line
            var whiteMat = TextureFactory.StdMat(Color.white, 0.85f);
            for (int i = 0; i < 10; i++)
            {
                Vector3 gp = track.PositionAt(s - 8f - i * 7f, (i % 2 == 0 ? -3.2f : 3.2f), out tangent, out lateral);
                // first row staggered on pole; simplified alternating slots
                var slot = GameObject.CreatePrimitive(PrimitiveType.Plane);
                slot.transform.SetParent(root);
                slot.transform.position = gp + Vector3.up * 0.045f;
                slot.transform.rotation = Quaternion.LookRotation(tangent, Vector3.up);
                slot.transform.localScale = new Vector3(0.13f, 1f, 0.24f); // 1.3 x 2.4 m painted slot patch
                slot.GetComponent<MeshRenderer>().sharedMaterial = whiteMat;
                slot.isStatic = true;
            }
        }

        // ---------- terrain ----------
        float TerrainHeight(Vector3 xz)
        {
            float x = xz.x, z = xz.z;
            float h = 0f;
            h += Mathf.Sin(x * 0.004f + z * 0.0021f) * 14f;
            h += Mathf.Sin(z * 0.0061f - x * 0.0017f) * 9f;
            h += Mathf.Sin((x + z) * 0.011f) * 3.2f;
            h += Mathf.Sin(x * 0.021f) * Mathf.Cos(z * 0.017f) * 1.6f;
            float distCentre = Mathf.Sqrt(x * x + z * z);
            // rise towards distant ring + dip south to sea
            h += Mathf.Clamp((distCentre - 1500f) * 0.02f, 0f, 55f);
            if (z > 900f) h -= (z - 900f) * 0.03f; // towards ocean (south)
            return h;
        }

        float NearestTrackDistanceAndHeight(Vector3 p, out float trackY)
        {
            // coarse search every 8th sample then refine
            float best = float.MaxValue; trackY = 0f; int bestI = 0;
            int n = track.Count;
            for (int i = 0; i < n; i += 8)
            {
                float d = (track.Samples[i].position - p).sqrMagnitude;
                if (d < best) { best = d; bestI = i; }
            }
            for (int k = -8; k <= 8; k++)
            {
                int i = (bestI + k) % n; if (i < 0) i += n;
                float d = (track.Samples[i].position - p).sqrMagnitude;
                if (d < best) { best = d; bestI = i; }
            }
            trackY = track.Samples[bestI].position.y;
            return Mathf.Sqrt(best);
        }

        void BuildTerrain()
        {
            // bounds from samples
            float minX = float.MaxValue, maxX = float.MinValue, minZ = float.MaxValue, maxZ = float.MinValue;
            foreach (var s in track.Samples)
            {
                minX = Mathf.Min(minX, s.position.x); maxX = Mathf.Max(maxX, s.position.x);
                minZ = Mathf.Min(minZ, s.position.z); maxZ = Mathf.Max(maxZ, s.position.z);
            }
            float pad = 750f;
            minX -= pad; maxX += pad; minZ -= pad; maxZ += pad;

            int res = 90;
            var mb = new MeshBuilder();
            Vector3[,] grid = new Vector3[res + 1, res + 1];
            Color dryGrass = new Color(0.55f, 0.52f, 0.26f);
            Color green = new Color(0.32f, 0.48f, 0.22f);
            Color dirt = new Color(0.62f, 0.52f, 0.34f);
            System.Random rng = new System.Random(11);
            for (int iz = 0; iz <= res; iz++)
                for (int ix = 0; ix <= res; ix++)
                {
                    float fx = Mathf.Lerp(minX, maxX, ix / (float)res);
                    float fz = Mathf.Lerp(minZ, maxZ, iz / (float)res);
                    float ty;
                    float dTrack = NearestTrackDistanceAndHeight(new Vector3(fx, 0, fz), out ty);
                    float h = TerrainHeight(new Vector3(fx, 0, fz)) + 6f;
                    float blend = Mathf.Clamp01((dTrack - 16f) / 55f);
                    float smoothBlend = blend * blend * (3f - 2f * blend);
                    float finalY = Mathf.Lerp(ty - 0.45f, h, smoothBlend);
                    grid[ix, iz] = new Vector3(fx, finalY, fz);
                }
            for (int iz = 0; iz < res; iz++)
                for (int ix = 0; ix < res; ix++)
                {
                    Vector3 a = grid[ix, iz], b = grid[ix + 1, iz], c = grid[ix + 1, iz + 1], d = grid[ix, iz + 1];
                    float nse = (Mathf.Sin(a.x * 0.05f) + Mathf.Cos(a.z * 0.043f)) * 0.5f + 0.5f;
                    Color col = Color.Lerp(dryGrass, green, nse);
                    if (rng.NextDouble() < 0.12) col = Color.Lerp(col, dirt, 0.6f);
                    mb.AddQuad(a, b, c, d, col);
                }
            var mat = TextureFactory.StdMat(Color.white, 1f, 0f, null, true);
            var go = mb.Build("Terrain", mat, root);
            go.isStatic = true;

            // ocean glint plane to the south
            var sea = GameObject.CreatePrimitive(PrimitiveType.Plane);
            sea.name = "Sea";
            sea.transform.SetParent(root);
            sea.transform.position = new Vector3(0f, -6f, maxZ + 900f);
            sea.transform.localScale = new Vector3(600f, 1f, 220f);
            sea.GetComponent<MeshRenderer>().sharedMaterial = TextureFactory.StdMat(new Color(0.10f, 0.32f, 0.55f), 0.25f, 0f);
            sea.isStatic = true;
        }

        // ---------- scenery ----------
        void TextLabel(string text, Vector3 pos, Quaternion rot, float size, Color color, Transform parent)
        {
            GameObject go = new GameObject("Label_" + text);
            go.transform.SetParent(parent);
            go.transform.position = pos;
            go.transform.rotation = rot;
            TextMesh tm = go.AddComponent<TextMesh>();
            tm.text = text;
            tm.fontSize = 64;
            tm.characterSize = size;
            tm.anchor = TextAnchor.MiddleCenter;
            tm.alignment = TextAlignment.Center;
            tm.color = color;
            tm.font = Resources.GetBuiltinResource<Font>("Arial.ttf");
            // render on top of board slightly: offset handled by caller
        }

        void BuildScenery()
        {
            var scenery = new MeshBuilder();
            var tyreMatObj = TextureFactory.StdMat(Color.white, 0.9f, 0f, null, true);

            // --- tyre stacks at heavy corners (outside) ---
            Color tyreBlack = new Color(0.08f, 0.08f, 0.09f);
            Color tyreRed = new Color(0.75f, 0.12f, 0.12f);
            Color tyreWhite = new Color(0.88f, 0.88f, 0.86f);
            int n = track.Count;
            int trayIndex = 0;
            for (int i = 0; i < n; i += 14)
            {
                var smp = track.Samples[i];
                if (Mathf.Abs(smp.signedCurvature) < 0.010f) continue;
                float outside = smp.signedCurvature > 0 ? -1f : 1f;
                Vector3 basePos = smp.position + smp.lateral * (outside * (smp.width * 0.5f + 8.5f));
                basePos.y += smp.banking * (outside * (smp.width * 0.5f + 8.5f));
                // stack of 3 tyres
                for (int t = 0; t < 3; t++)
                {
                    var m = Matrix4x4.TRS(basePos + Vector3.up * (0.28f + t * 0.42f), Quaternion.identity, Vector3.one);
                    Color cc = (trayIndex % 3 == 0) ? (t == 1 ? tyreRed : tyreBlack) : (t == 1 ? tyreWhite : tyreBlack);
                    scenery.AddCylinder(m, 0.36f, 0.36f, 0.34f, 10, cc);
                }
                trayIndex++;
            }

            // --- advertising boards along main straight + corners ---
            Color[] boardCols =
            {
                new Color(0.85f,0.10f,0.12f), new Color(0.08f,0.25f,0.75f), new Color(0.05f,0.05f,0.06f),
                new Color(0.95f,0.75f,0.10f), new Color(0.10f,0.55f,0.25f), new Color(0.92f,0.92f,0.92f)
            };
            string[] boardTexts = { "PORTIMAO", "ALGARVE", "GP BIKES LITE", "VALENCIA TEST", "PORTUGAL", "MOTOGP" };
            for (int i = 0; i < n; i += 36)
            {
                var smp = track.Samples[i];
                bool onStraight = Mathf.Abs(smp.signedCurvature) < 0.004f;
                float side = (i / 36) % 2 == 0 ? -1f : 1f;
                float dist = smp.width * 0.5f + 10f;
                Vector3 pos = smp.position + smp.lateral * (side * dist);
                pos.y += smp.banking * (side * dist) + 0.4f;
                Quaternion rot = Quaternion.LookRotation(-smp.lateral * side, Vector3.up);
                var m = Matrix4x4.TRS(pos + Vector3.up * 0.55f, rot, Vector3.one);
                scenery.AddBox(m, new Vector3(9f, 1.1f, 0.18f), boardCols[(i / 36) % boardCols.Length]);
                // posts
                scenery.AddBox(Matrix4x4.TRS(pos + Vector3.up * 0.2f, rot, Vector3.one), new Vector3(0.18f, 1.2f, 0.18f), new Color(0.3f, 0.3f, 0.3f));
                if (onStraight && (i / 36) % 1 == 0)
                {
                    Vector3 labelPos = pos - smp.lateral * side * 0.16f + Vector3.up * 1.0f;
                    // offset label slightly toward track (above board face is handled by TextMesh billboard-less facing)
                    TextLabel(boardTexts[(i / 36) % boardTexts.Length], labelPos, rot, 0.55f, Color.white, root);
                }
            }

            // --- floodlight poles ---
            Color poleCol = new Color(0.55f, 0.57f, 0.60f);
            for (int i = 12; i < n; i += 110)
            {
                var smp = track.Samples[i];
                float side = (i % 220 == 12) ? -1f : 1f;
                Vector3 pos = smp.position + smp.lateral * (side * (smp.width * 0.5f + 16f));
                pos.y += smp.banking * (side * (smp.width * 0.5f + 16f));
                Matrix4x4 m = Matrix4x4.TRS(pos + Vector3.up * 7f, Quaternion.identity, Vector3.one);
                scenery.AddCylinder(m, 0.22f, 0.16f, 14f, 8, poleCol);
                // head bar
                Quaternion rot = Quaternion.LookRotation(-smp.lateral * side, Vector3.up);
                scenery.AddBox(Matrix4x4.TRS(pos + Vector3.up * 14.2f, rot, Vector3.one), new Vector3(2.6f, 0.7f, 0.25f), new Color(0.18f, 0.18f, 0.2f));
            }

            // --- trees (merged: trunk + 2 spheres of dry Algarve green) ---
            System.Random rng = new System.Random(23);
            int trees = 0;
            for (int attempt = 0; attempt < 900 && trees < 170; attempt++)
            {
                float ang = (float)rng.NextDouble() * Mathf.PI * 2f;
                float rad = 350f + (float)rng.NextDouble() * 900f;
                Vector3 p = new Vector3(Mathf.Cos(ang) * rad * 1.25f, 0, Mathf.Sin(ang) * rad * 0.8f);
                float ty; float dTrack = NearestTrackDistanceAndHeight(p, out ty);
                if (dTrack < 28f) continue;
                float h = TerrainHeight(p) + 6f;
                float finalY = Mathf.Lerp(ty - 0.45f, h, Mathf.Clamp01((dTrack - 16f) / 55f));
                p.y = finalY;
                float trunkH = 2.2f + (float)rng.NextDouble() * 1.6f;
                scenery.AddCylinder(Matrix4x4.TRS(p + Vector3.up * (trunkH * 0.5f), Quaternion.identity, Vector3.one),
                    0.16f, 0.11f, trunkH, 6, new Color(0.38f, 0.28f, 0.18f));
                Color leaf = Color.Lerp(new Color(0.28f, 0.42f, 0.18f), new Color(0.45f, 0.50f, 0.22f), (float)rng.NextDouble());
                float cr = 1.8f + (float)rng.NextDouble() * 1.7f;
                scenery.AddSphere(Matrix4x4.TRS(p + Vector3.up * (trunkH + cr * 0.75f), Quaternion.identity, Vector3.one), cr, 7, 5, leaf);
                scenery.AddSphere(Matrix4x4.TRS(p + new Vector3(cr * 0.7f, trunkH + cr * 0.45f, cr * 0.3f), Quaternion.identity, Vector3.one), cr * 0.62f, 6, 4, leaf);
                trees++;
            }

            scenery.Build("SceneryMerged", tyreMatObj, root).isStatic = true;
            BuildBuildings();
        }

        void BuildBuildings()
        {
            // Pit building + grandstand along main straight (inside = -lateral? straight heading +X, inside of lap is right/south side = +lateral? buildings placed on -z side (north) and +z side alternating by PositionAt lateral param)
            float s = track.StartS;
            Vector3 tangent, lateral;

            // PIT BUILDING (north side, lateral -28)
            Vector3 pitPos = track.PositionAt(s + 30f, -34f, out tangent, out lateral);
            pitPos.y = track.PositionAt(s + 30f, 0f, out tangent, out lateral).y;
            Quaternion rot = Quaternion.LookRotation(tangent, Vector3.up);
            var pit = GameObject.CreatePrimitive(PrimitiveType.Cube);
            pit.name = "PitBuilding";
            pit.transform.SetParent(root);
            pit.transform.position = pitPos + Vector3.up * 7f;
            pit.transform.rotation = rot;
            pit.transform.localScale = new Vector3(10f, 14f, 150f);
            pit.GetComponent<MeshRenderer>().sharedMaterial = TextureFactory.StdMat(new Color(0.92f, 0.92f, 0.94f), 0.5f);
            pit.isStatic = true;

            var glass = GameObject.CreatePrimitive(PrimitiveType.Cube);
            glass.transform.SetParent(root);
            Vector3 glassPos = track.PositionAt(s + 30f, -26.8f, out tangent, out lateral);
            glass.transform.position = glassPos + Vector3.up * 8.5f;
            glass.transform.rotation = rot;
            glass.transform.localScale = new Vector3(0.6f, 3.2f, 130f);
            glass.GetComponent<MeshRenderer>().sharedMaterial = TextureFactory.StdMat(new Color(0.12f, 0.28f, 0.42f), 0.15f, 0.6f);
            glass.isStatic = true;
            TextLabel("AUTODROMO INTERNACIONAL DO ALGARVE", pitPos + Vector3.up * 12.6f + lateral * 5.3f, Quaternion.LookRotation(lateral, Vector3.up), 1.1f, new Color(0.1f, 0.1f, 0.12f), root);

            // GRANDSTAND opposite (south side, lateral +30) stepped with crowd texture
            for (int step = 0; step < 6; step++)
            {
                Vector3 gp = track.PositionAt(s - 60f, 30f + step * 2.2f, out tangent, out lateral);
                float baseY = track.PositionAt(s - 60f, 0f, out tangent, out lateral).y;
                var block = GameObject.CreatePrimitive(PrimitiveType.Cube);
                block.transform.SetParent(root);
                block.transform.position = new Vector3(gp.x, baseY + 1.2f + step * 1.05f, gp.z);
                block.transform.rotation = rot;
                block.transform.localScale = new Vector3(9f, 2.4f, 150f);
                block.GetComponent<MeshRenderer>().sharedMaterial = TextureFactory.StdMat(Color.white, 0.9f, 0f, TextureFactory.CrowdTexture(step + 1));
                block.isStatic = true;
            }
            // grandstand roof
            var roof = GameObject.CreatePrimitive(PrimitiveType.Cube);
            roof.transform.SetParent(root);
            Vector3 roofPos = track.PositionAt(s - 60f, 36f, out tangent, out lateral);
            float roofBaseY = track.PositionAt(s - 60f, 0f, out tangent, out lateral).y;
            roof.transform.position = new Vector3(roofPos.x, roofBaseY + 11f, roofPos.z);
            roof.transform.rotation = rot;
            roof.transform.localScale = new Vector3(12f, 0.4f, 155f);
            roof.GetComponent<MeshRenderer>().sharedMaterial = TextureFactory.StdMat(new Color(0.85f, 0.86f, 0.88f), 0.4f, 0.3f);
            roof.isStatic = true;

            // START GANTRY over start line
            var gantryMat = TextureFactory.StdMat(new Color(0.16f, 0.16f, 0.18f), 0.4f, 0.6f);
            Vector3 centre = track.PositionAt(s, 0f, out tangent, out lateral);
            foreach (float side in new[] { -1f, 1f })
            {
                Vector3 pp = track.PositionAt(s, side * 11.5f, out tangent, out lateral);
                var pillar = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                pillar.transform.SetParent(root);
                pillar.transform.position = pp + Vector3.up * 3.4f;
                pillar.transform.rotation = Quaternion.LookRotation(tangent, Vector3.up);
                pillar.transform.localScale = new Vector3(0.8f, 7f, 0.8f);
                pillar.GetComponent<MeshRenderer>().sharedMaterial = gantryMat;
                pillar.isStatic = true;
            }
            var beam = GameObject.CreatePrimitive(PrimitiveType.Cube);
            beam.transform.SetParent(root);
            beam.transform.position = centre + Vector3.up * 7f;
            beam.transform.rotation = Quaternion.LookRotation(tangent, Vector3.up);
            beam.transform.localScale = new Vector3(23f, 1.5f, 0.7f);
            beam.GetComponent<MeshRenderer>().sharedMaterial = TextureFactory.StdMat(new Color(0.82f, 0.08f, 0.10f), 0.45f);
            beam.isStatic = true;
            TextLabel("PORTIMAO", centre + Vector3.up * 7f - tangent * 0.45f, Quaternion.LookRotation(-tangent, Vector3.up), 0.85f, Color.white, root);

            // Corner number boards (100m / 50m + turn markers) - simple coloured boxes at heavy corners
            var mb = new MeshBuilder();
            int n = track.Count;
            int cornerNo = 0;
            bool inCorner = false;
            for (int i = 0; i < n; i += 2)
            {
                var smp = track.Samples[i];
                bool heavy = Mathf.Abs(smp.signedCurvature) > 0.016f;
                if (heavy && !inCorner)
                {
                    inCorner = true; cornerNo++;
                    float outside = smp.signedCurvature > 0 ? -1f : 1f;
                    Vector3 pos = smp.position + smp.lateral * (outside * (smp.width * 0.5f + 4f));
                    pos.y += 1f;
                    Quaternion r2 = Quaternion.LookRotation(-smp.lateral * outside, Vector3.up);
                    mb.AddBox(Matrix4x4.TRS(pos, r2, Vector3.one), new Vector3(1.6f, 2f, 0.15f), cornerNo % 2 == 0 ? new Color(0.9f, 0.75f, 0.1f) : new Color(0.15f, 0.15f, 0.16f));
                    TextLabel("T" + cornerNo, pos + Vector3.up * 0.2f - smp.lateral * outside * 0.12f, r2, 0.65f, Color.white, root);
                }
                else if (!heavy) inCorner = false;
            }
            mb.Build("CornerBoards", TextureFactory.StdMat(Color.white, 0.8f, 0f, null, true), root).isStatic = true;
        }

        void BuildSkyAndLights()
        {
            // gradient dome
            var dome = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            dome.name = "SkyDome";
            dome.transform.SetParent(root);
            // negative X flips winding so the inside of the sphere is visible (unlit sky dome)
            dome.transform.localScale = new Vector3(-6000f, 2600f, 6000f);
            var skyMat = TextureFactory.UnlitMat(Color.white, TextureFactory.GradientSkyTexture());
            skyMat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.One);
            skyMat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.Zero);
            skyMat.SetInt("_ZWrite", 0);
            skyMat.renderQueue = -10;
            var mr = dome.GetComponent<MeshRenderer>();
            mr.sharedMaterial = skyMat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
            // render both faces (we see the inside of the dome)
            mr.material.renderQueue = -10;
            Destroy(dome.GetComponent<Collider>());

            // sun (late afternoon Algarve)
            var sunGO = new GameObject("Sun");
            sunGO.transform.SetParent(root);
            var sun = sunGO.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.intensity = 1.25f;
            sun.color = new Color(1f, 0.92f, 0.80f);
            sun.shadows = LightShadows.Soft;
            sunGO.transform.rotation = Quaternion.Euler(38f, -125f, 0f);

            var amb = new GameObject("Ambient");
            amb.transform.SetParent(root);
            var hemi = amb.AddComponent<Light>();
            hemi.type = LightType.Directional;
            hemi.intensity = 0.28f;
            hemi.color = new Color(0.65f, 0.75f, 0.95f);
            hemi.shadows = LightShadows.None;
            amb.transform.rotation = Quaternion.Euler(80f, 30f, 0f);

            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = new Color(0.88f, 0.84f, 0.76f);
            RenderSettings.fogDensity = 0.00055f;
            RenderSettings.ambientLight = new Color(0.55f, 0.58f, 0.62f);
        }
    }
}
