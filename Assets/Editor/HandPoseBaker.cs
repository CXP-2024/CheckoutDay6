using System;
using System.Collections.Generic;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace CheckoutDay6.Editor
{
    /// <summary>
    /// Bakes the named finger poses of <see cref="HandPose"/> for one character.
    ///
    /// The poses are written in Unity's Humanoid muscle space and turned into bone rotations
    /// by the avatar itself (HumanPoseHandler), so each joint moves about the axis and inside
    /// the range that the avatar definition gives it.
    /// </summary>
    public static class HandPoseBaker
    {
        /// <summary>One digit in muscle units, -1..1: Stretched runs from curled shut to fully extended, Spread from pressed together to splayed.</summary>
        public struct Digit
        {
            public float First, Spread, Second, Third;
            public Digit(float first, float spread, float second, float third) { First = first; Spread = spread; Second = second; Third = third; }
        }

        public class Def
        {
            public Digit Thumb, Index, Middle, Ring, Little;
            public Def(Digit thumb, Digit index, Digit middle, Digit ring, Digit little) { Thumb = thumb; Index = index; Middle = middle; Ring = ring; Little = little; }
        }

        private static Digit D(float first, float spread, float second, float third) => new Digit(first, spread, second, third);

        /// <summary>
        /// Relaxed, Pinch and Knob are the hand presets of VoxHands
        /// (Hiroki Omae, MIT licence, https://github.com/hiroki-o/VoxHands): "Relaxed",
        /// "Pick up a thin object" and "Grab a dial control"; Grip is its "Hold something
        /// tightly" opened up for a thicker handle. The others are written in the same units.
        /// </summary>
        public static readonly Dictionary<HandPose, Def> Defs = new Dictionary<HandPose, Def>
        {
            [HandPose.Relaxed] = new Def(D(-1f, 0.251f, -0.271f, 1f), D(0.927f, -0.469f, 0.619f, 0.824f), D(0.711f, -0.509f, 0.455f, 0.495f), D(0.643f, -0.509f, 0.183f, 0.739f), D(0.591f, -0.509f, 0.478f, 0.643f)),
            [HandPose.Open] = new Def(D(-0.6f, 0.5f, 0.6f, 0.8f), D(0.85f, -0.2f, 0.85f, 0.85f), D(0.85f, -0.4f, 0.85f, 0.85f), D(0.85f, -0.4f, 0.85f, 0.85f), D(0.85f, -0.2f, 0.85f, 0.85f)),
            [HandPose.Cup] = new Def(D(-0.9f, 0.3f, 0.1f, 0.6f), D(0.6f, -0.4f, 0.45f, 0.5f), D(0.5f, -0.5f, 0.35f, 0.4f), D(0.4f, -0.5f, 0.3f, 0.35f), D(0.25f, -0.5f, 0.3f, 0.3f)),
            [HandPose.Pinch] = new Def(D(-1f, -1f, -0.691f, 1f), D(-0.311f, -0.012f, 0.321f, 0.332f), D(-0.662f, 1f, 0.565f, -0.201f), D(-0.678f, -1f, 0.285f, 0.2f), D(-0.447f, -1f, -0.173f, 0.071f)),
            [HandPose.Paper] = new Def(D(-1f, -1f, -0.6f, 0.2f), D(0.86f, -0.3f, 0.84f, 0.84f), D(0.84f, -0.4f, 0.82f, 0.82f), D(0.82f, -0.4f, 0.8f, 0.8f), D(0.8f, -0.3f, 0.78f, 0.78f)),
            [HandPose.Grip] = new Def(D(-1f, -0.7f, -0.35f, 0.1f), D(-0.25f, -0.85f, -0.5f, -0.25f), D(-0.4f, -1f, -0.5f, -0.2f), D(-0.45f, -0.9f, -0.5f, -0.1f), D(-0.45f, -0.9f, -0.5f, -0.1f)),
            [HandPose.Hook] = new Def(D(-1f, 0f, -0.2f, 0.4f), D(0.5f, -0.6f, -0.9f, -0.6f), D(0.5f, -0.7f, -0.95f, -0.65f), D(0.45f, -0.7f, -0.95f, -0.65f), D(0.4f, -0.7f, -0.9f, -0.6f)),
            [HandPose.Lever] = new Def(D(-1f, -0.3f, -0.3f, 0.3f), D(0.05f, -0.6f, 0f, 0.2f), D(0f, -0.7f, -0.05f, 0.15f), D(-0.05f, -0.7f, -0.1f, 0.15f), D(-0.1f, -0.7f, -0.1f, 0.1f)),
            [HandPose.Knob] = new Def(D(-0.523f, -0.957f, -0.523f, -0.523f), D(-0.523f, -0.957f, -0.523f, -0.523f), D(-0.523f, -0.957f, -0.523f, -0.523f), D(-0.523f, -0.957f, -0.523f, -0.523f), D(-0.523f, -0.957f, -0.523f, -0.523f))
        };

        private static readonly string[] FingerNames = { "Thumb", "Index", "Middle", "Ring", "Little" };

        /// <summary>How far below the knuckle's centre the skin of the palm side of a finger is: where a held sheet lies.</summary>
        private const float PaperSkin = 0.012f;

        /// <summary>
        /// A hand shape read straight out of a Humanoid animation clip: the twenty finger
        /// muscle curves of one hand at one moment. Null if the clip has no finger curves.
        /// </summary>
        public static Def FromClip(AnimationClip clip, float time, bool left, StringBuilder report)
        {
            if (clip == null) return null;
            string hand = left ? "LeftHand" : "RightHand";
            var curves = new Dictionary<string, AnimationCurve>();
            foreach (var b in AnimationUtility.GetCurveBindings(clip))
                if (b.propertyName.StartsWith(hand + ".")) curves[b.propertyName] = AnimationUtility.GetEditorCurve(clip, b);
            if (curves.Count < 20)
            {
                report?.AppendLine($"WARNING {clip.name}: {curves.Count} finger curves for {hand}; its hand shape is not used");
                return null;
            }
            Digit Read(string finger)
            {
                float V(string part) => curves.TryGetValue($"{hand}.{finger}.{part}", out AnimationCurve c) ? c.Evaluate(time) : 0f;
                return new Digit(V("1 Stretched"), V("Spread"), V("2 Stretched"), V("3 Stretched"));
            }
            var def = new Def(Read("Thumb"), Read("Index"), Read("Middle"), Read("Ring"), Read("Little"));
            report?.AppendLine($"hand shape from {clip.name} at {time:F1}s ({hand}): thumb {def.Thumb.First:F2}/{def.Thumb.Spread:F2}/{def.Thumb.Second:F2}/{def.Thumb.Third:F2} index {def.Index.First:F2}/{def.Index.Spread:F2}/{def.Index.Second:F2}/{def.Index.Third:F2} middle {def.Middle.First:F2}/{def.Middle.Second:F2}/{def.Middle.Third:F2} ring {def.Ring.First:F2}/{def.Ring.Second:F2}/{def.Ring.Third:F2} little {def.Little.First:F2}/{def.Little.Second:F2}/{def.Little.Third:F2}");
            return def;
        }

        /// <summary>
        /// Bakes every pose in <see cref="Defs"/>, then any extra ones (for the pose lab) after
        /// them. The character is left exactly as it was.
        /// </summary>
        public static ViewArms.PoseData[] Bake(Animator anim, ViewArms arms, StringBuilder report, IList<Def> extra = null)
        {
            if (anim == null || anim.avatar == null || !anim.avatar.isHuman)
            {
                report?.AppendLine("WARNING the arms' character is not a Humanoid; fingers will stay flat");
                return null;
            }
            Transform root = anim.transform;
            Transform[] all = root.GetComponentsInChildren<Transform>(true);
            var savedPos = new Vector3[all.Length];
            var savedRot = new Quaternion[all.Length];
            for (int i = 0; i < all.Length; i++) { savedPos[i] = all[i].localPosition; savedRot[i] = all[i].localRotation; }

            // Fingertips: the rig stops at the last joint, so the pad is that joint's own
            // direction carried on a little further.
            var arm = new[] { arms.Left, arms.Right };
            var tips = new Vector3[2][];
            for (int s = 0; s < 2; s++)
            {
                var chains = new[] { arm[s].Thumb, arm[s].Index, arm[s].Middle, arm[s].Ring, arm[s].Little };
                tips[s] = new Vector3[5];
                for (int f = 0; f < 5; f++)
                {
                    Transform mid = chains[f][1], last = chains[f][2];
                    if (mid == null || last == null) continue;
                    Vector3 d = last.position - mid.position;
                    tips[s][f] = Quaternion.Inverse(last.rotation) * d.normalized * (d.magnitude * 0.85f);
                }
            }

            var handler = new HumanPoseHandler(anim.avatar, root);
            var bind = new HumanPose();
            handler.GetHumanPose(ref bind);
            string[] muscles = HumanTrait.MuscleName;
            int Muscle(string side, string finger, string part) => Array.IndexOf(muscles, $"{side} {finger} {part}");

            if (report != null)
            {
                int i1 = Muscle("Left", "Index", "1 Stretched"), i2 = Muscle("Left", "Index", "2 Stretched"), sp = Muscle("Left", "Index", "Spread");
                int t1 = Muscle("Left", "Thumb", "1 Stretched"), ts = Muscle("Left", "Thumb", "Spread"), t2 = Muscle("Left", "Thumb", "2 Stretched");
                report.AppendLine($"hand poses: bind muscles index {bind.muscles[i1]:F2}/{bind.muscles[i2]:F2} spread {bind.muscles[sp]:F2}, thumb {bind.muscles[t1]:F2}/{bind.muscles[t2]:F2} spread {bind.muscles[ts]:F2}; " +
                                  $"limits index1 {HumanTrait.GetMuscleDefaultMin(i1):F0}..{HumanTrait.GetMuscleDefaultMax(i1):F0}, index2 {HumanTrait.GetMuscleDefaultMin(i2):F0}..{HumanTrait.GetMuscleDefaultMax(i2):F0}, " +
                                  $"thumb1 {HumanTrait.GetMuscleDefaultMin(t1):F0}..{HumanTrait.GetMuscleDefaultMax(t1):F0}, thumb spread {HumanTrait.GetMuscleDefaultMin(ts):F0}..{HumanTrait.GetMuscleDefaultMax(ts):F0}, thumb2 {HumanTrait.GetMuscleDefaultMin(t2):F0}..{HumanTrait.GetMuscleDefaultMax(t2):F0}");
            }

            var defs = new List<(string name, Def def)>();
            foreach (HandPose p in Enum.GetValues(typeof(HandPose)))
                defs.Add((p.ToString(), Defs.TryGetValue(p, out Def d) ? d : Defs[HandPose.Relaxed]));
            if (extra != null)
                for (int i = 0; i < extra.Count; i++) defs.Add(("extra" + i, extra[i]));

            var result = new ViewArms.PoseData[defs.Count];
            Vector3 bodyUp = root.up;

            void Apply(Digit[][] sides)
            {
                var pose = new HumanPose { bodyPosition = bind.bodyPosition, bodyRotation = bind.bodyRotation, muscles = (float[])bind.muscles.Clone() };
                for (int s = 0; s < 2; s++)
                {
                    string side = s == 0 ? "Left" : "Right";
                    for (int f = 0; f < 5; f++)
                    {
                        int m;
                        if ((m = Muscle(side, FingerNames[f], "1 Stretched")) >= 0) pose.muscles[m] = sides[s][f].First;
                        if ((m = Muscle(side, FingerNames[f], "Spread")) >= 0) pose.muscles[m] = sides[s][f].Spread;
                        if ((m = Muscle(side, FingerNames[f], "2 Stretched")) >= 0) pose.muscles[m] = sides[s][f].Second;
                        if ((m = Muscle(side, FingerNames[f], "3 Stretched")) >= 0) pose.muscles[m] = sides[s][f].Third;
                    }
                }
                handler.SetHumanPose(ref pose);
            }

            // The grip is not a stock fist: each finger starts open and closes, joint by joint
            // from the knuckle out, until it meets the barrel of the torch that is actually
            // held. (The way hand poses are made for VR hands: close until contact.)
            Digit[][] grasp = null;
            if (arms.TorchRadius > 0.005f && arm[0].Hand != null && arm[1].Hand != null && arm[1].Index[0] != null && arm[1].Middle[0] != null && arm[1].Little[0] != null && arm[0].Index[0] != null && arm[0].Middle[0] != null && arm[0].Little[0] != null)
            {
                grasp = new Digit[2][];
                float[] thick = { 0.0105f, 0.0088f, 0.0088f, 0.0084f, 0.0074f };
                for (int s = 0; s < 2; s++)
                    grasp[s] = new[] { D(-0.5f, 0.6f, 0.6f, 0.7f), D(0.7f, -0.1f, 0.7f, 0.7f), D(0.7f, -0.45f, 0.7f, 0.7f), D(0.7f, -0.5f, 0.7f, 0.7f), D(0.7f, -0.35f, 0.7f, 0.7f) };
                // Parts: 0 = first joint, 1 = spread, 2 = second joint, 3 = third joint. A finger
                // closes the way a real one does, all three joints curling together, until some
                // part of it meets the barrel; then what lies beyond that joint curls on by itself.
                var phases = new int[5][][];
                var lowest = new float[5][];
                phases[0] = new[] { new[] { 1 }, new[] { 0 }, new[] { 2, 3 } };
                lowest[0] = new[] { -1f, -1f, -1f, -0.6f };
                for (int f = 1; f < 5; f++)
                {
                    phases[f] = new[] { new[] { 0, 2, 3 }, new[] { 2, 3 }, new[] { 3 } };
                    lowest[f] = new[] { -1f, 0f, -1f, -0.85f };
                }
                float Get(Digit d, int part) => part == 0 ? d.First : part == 1 ? d.Spread : part == 2 ? d.Second : d.Third;
                Digit Set(Digit d, int part, float value)
                {
                    if (part == 0) d.First = value; else if (part == 1) d.Spread = value; else if (part == 2) d.Second = value; else d.Third = value;
                    return d;
                }
                // The first bone a set of parts moves.
                int FromJoint(int[] parts) => parts[0] == 0 || parts[0] == 1 ? 0 : parts[0] == 2 ? 1 : 2;
                // How far the nearest point of a finger's moving part is from the barrel's skin.
                float Clearance(int s, int f, int fromJoint)
                {
                    var chains = new[] { arm[s].Thumb, arm[s].Index, arm[s].Middle, arm[s].Ring, arm[s].Little };
                    Transform[] ch = chains[f];
                    if (ch[0] == null || ch[1] == null || ch[2] == null) return 1f;
                    Quaternion frame = ViewArms.HandFrameOf(arm[s].Hand, arm[s].Index[0], arm[s].Middle[0], arm[s].Little[0], bodyUp, out _);
                    arms.TorchBarrel(s == 0, out Vector3 bp, out Vector3 ba, out float br);
                    Vector3 p0 = arm[s].Hand.position + frame * bp, axis = (frame * ba).normalized;
                    Vector3 tip = ch[2].position + ch[2].rotation * tips[s][f];
                    var joints = new[] { ch[0].position, ch[1].position, ch[2].position, tip };
                    float least = 1f;
                    for (int k = fromJoint; k < 3; k++)
                        for (int i = 1; i <= 3; i++)
                        {
                            Vector3 pt = Vector3.Lerp(joints[k], joints[k + 1], i / 3f);
                            float along = Vector3.Dot(pt - p0, axis);
                            if (along < -0.085f || along > 0.1f) continue;
                            float dist = Vector3.Cross(pt - p0, axis).magnitude - br - thick[f];
                            if (dist < least) least = dist;
                        }
                    return least;
                }
                var at = new int[2, 5];
                const float step = 0.03f;
                for (int guard = 0; guard < 500; guard++)
                {
                    bool any = false;
                    var before = new Digit[2][];
                    var tried = new bool[2, 5];
                    var was = new float[2, 5];
                    // A finger that starts out resting on the barrel may still close; what stops
                    // it is pressing further in.
                    Apply(grasp);
                    for (int s = 0; s < 2; s++)
                        for (int f = 0; f < 5; f++)
                            if (at[s, f] < phases[f].Length) was[s, f] = Clearance(s, f, FromJoint(phases[f][at[s, f]]));
                    for (int s = 0; s < 2; s++)
                    {
                        before[s] = (Digit[])grasp[s].Clone();
                        for (int f = 0; f < 5; f++)
                        {
                            if (at[s, f] >= phases[f].Length) continue;
                            bool moved = false;
                            foreach (int part in phases[f][at[s, f]])
                            {
                                float now = Get(grasp[s][f], part);
                                if (now <= lowest[f][part] + 1e-4f) continue;
                                grasp[s][f] = Set(grasp[s][f], part, Mathf.Max(lowest[f][part], now - step));
                                moved = true;
                            }
                            if (!moved) { at[s, f]++; continue; }
                            tried[s, f] = true;
                            any = true;
                        }
                    }
                    if (!any)
                    {
                        bool left = false;
                        for (int s = 0; s < 2; s++)
                            for (int f = 0; f < 5; f++) left |= at[s, f] < phases[f].Length;
                        if (!left) break;
                        continue;
                    }
                    Apply(grasp);
                    for (int s = 0; s < 2; s++)
                        for (int f = 0; f < 5; f++)
                        {
                            if (!tried[s, f]) continue;
                            float gap = Clearance(s, f, FromJoint(phases[f][at[s, f]]));
                            // Skin gives a little; a finger is stopped once it would sink in further.
                            if (gap < -0.002f && gap < was[s, f] - 1e-5f)
                            {
                                grasp[s][f] = before[s][f];
                                at[s, f]++;
                            }
                        }
                }
                Apply(grasp);
                if (report != null)
                {
                    var sb = new StringBuilder("hand pose Grip closed round the torch (right hand):");
                    for (int f = 0; f < 5; f++)
                        sb.Append($" {FingerNames[f]} {grasp[1][f].First:F2}/{grasp[1][f].Spread:F2}/{grasp[1][f].Second:F2}/{grasp[1][f].Third:F2} gap {Clearance(1, f, 0) * 1000f:F0} mm;");
                    report.AppendLine(sb.ToString());
                }
            }
            // Two hand shapes come from the Rocketbox library's own document-handling clips
            // (same skeleton as these arms): the open hand reaching to take something, and the
            // hand that holds papers.
            Def reachDef = FromClip(ClipLab.LoadClip("m_documents_take"), 1.6f, true, report);
            Def holdDef = FromClip(ClipLab.LoadClip("m_documents_check"), 5f, true, report);
            int reachAt = defs.FindIndex(d => d.name == HandPose.Reach.ToString());
            if (reachAt >= 0) defs[reachAt] = (defs[reachAt].name, reachDef ?? Defs[HandPose.Open]);

            // The hand that holds a sheet is then fitted to the sheet itself, so that nothing
            // passes through the paper: every finger starts flat and curls toward the library
            // shape until its skin meets the back of the sheet, and the thumb is put where its
            // pad rests on the front.
            int paperAt = defs.FindIndex(d => d.name == HandPose.Paper.ToString());
            if (paperAt >= 0 && arm[0].Hand != null && arm[0].Index[0] != null && arm[0].Middle[0] != null && arm[0].Little[0] != null)
            {
                Def aim = holdDef ?? defs[paperAt].def;
                Digit[] to = { aim.Thumb, aim.Index, aim.Middle, aim.Ring, aim.Little };
                float[] thickP = { 0.0105f, 0.0088f, 0.0088f, 0.0084f, 0.0074f };
                var chain = new[] { arm[0].Thumb, arm[0].Index, arm[0].Middle, arm[0].Ring, arm[0].Little };
                Vector2 g = HandFrames.PaperGripFromCorner;
                // A point of the left hand in the sheet's own axes, measured from its bottom-left
                // corner: x along the bottom edge, z up the left edge, y out of the printed side.
                Vector3 OnSheet(Vector3 world)
                {
                    Quaternion frame = ViewArms.HandFrameOf(arm[0].Hand, arm[0].Index[0], arm[0].Middle[0], arm[0].Little[0], bodyUp, out _);
                    Vector3 contact = arm[0].Index[0].position + frame * new Vector3(0f, -PaperSkin, 0.02f);
                    return new Vector3(g.x, 0f, g.y) + HandFrames.HandOnPaper * (Quaternion.Inverse(frame) * (world - contact));
                }
                List<Vector3> Along(int f, int fromJoint)
                {
                    var pts = new List<Vector3>();
                    Transform[] ch = chain[f];
                    if (ch[0] == null || ch[1] == null || ch[2] == null) return pts;
                    Vector3 tip = ch[2].position + ch[2].rotation * tips[0][f];
                    var joints = new[] { ch[0].position, ch[1].position, ch[2].position, tip };
                    for (int k = fromJoint; k < 3; k++)
                        for (int i = 1; i <= 3; i++) pts.Add(Vector3.Lerp(joints[k], joints[k + 1], i / 3f));
                    return pts;
                }

                var fit = new Digit[5];
                fit[0] = D(-0.5f, 0.9f, 0.6f, 0.7f);
                for (int f = 1; f < 5; f++) fit[f] = new Digit(0.95f, to[f].Spread, 0.95f, 0.95f);
                var settled = new bool[5];
                for (int step = 1; step <= 40; step++)
                {
                    var before = (Digit[])fit.Clone();
                    float k = step / 40f;
                    for (int f = 1; f < 5; f++)
                        if (!settled[f]) fit[f] = new Digit(Mathf.Lerp(0.95f, to[f].First, k), to[f].Spread, Mathf.Lerp(0.95f, to[f].Second, k), Mathf.Lerp(0.95f, to[f].Third, k));
                    Apply(new[] { fit, fit });
                    for (int f = 1; f < 5; f++)
                    {
                        if (settled[f]) continue;
                        foreach (Vector3 pt in Along(f, 0))
                        {
                            Vector3 c = OnSheet(pt);
                            if (c.x > -0.003f && c.z > -0.003f && c.y > -thickP[f] + 0.001f) { settled[f] = true; break; }
                        }
                        if (settled[f]) fit[f] = before[f];
                    }
                }

                // The thumb: every way it can be held is tried, and the one kept is the one whose
                // pad lies on the front of the sheet just past the held point, with no part of
                // the thumb through the paper.
                Vector3 pad = new Vector3(g.x, 0f, g.y) + new Vector3(0.62f, 0f, 0.78f) * 0.006f;
                float Cost(Digit thumb)
                {
                    fit[0] = thumb;
                    Apply(new[] { fit, fit });
                    float cost = 0f;
                    foreach (Vector3 pt in Along(0, 0))
                    {
                        Vector3 c = OnSheet(pt);
                        if (c.x > 0f && c.z > 0f) cost += Mathf.Max(0f, 0.008f - c.y) * 2000f;
                    }
                    Vector3 tipC = OnSheet(chain[0][2].position + chain[0][2].rotation * tips[0][0]);
                    Vector3 lastC = OnSheet(chain[0][2].position);
                    cost += Mathf.Abs(tipC.y - 0.009f) * 400f;
                    cost += Mathf.Abs(lastC.y - 0.012f) * 150f;
                    cost += Mathf.Max(0f, 0.006f - Mathf.Min(tipC.x, tipC.z)) * 800f;
                    cost += new Vector2(tipC.x - pad.x, tipC.z - pad.z).magnitude * 60f;
                    cost += (Mathf.Abs(thumb.First - to[0].First) + Mathf.Abs(thumb.Spread - to[0].Spread) + Mathf.Abs(thumb.Second - to[0].Second) + Mathf.Abs(thumb.Third - to[0].Third)) * 0.05f;
                    return cost;
                }
                Digit bestThumb = to[0];
                float best = float.MaxValue;
                for (float a = -2f; a <= 0.61f; a += 0.2f)
                    for (float b = -1f; b <= 1.01f; b += 0.2f)
                        for (float c2 = -1f; c2 <= 0.81f; c2 += 0.3f)
                            for (float d3 = -0.6f; d3 <= 0.81f; d3 += 0.35f)
                            {
                                Digit t = D(a, b, c2, d3);
                                float cost = Cost(t);
                                if (cost < best) { best = cost; bestThumb = t; }
                            }
                foreach (float span in new[] { 0.1f, 0.05f, 0.025f })
                {
                    Digit centre = bestThumb;
                    for (int i = 0; i < 81; i++)
                    {
                        Digit t = D(Mathf.Clamp(centre.First + (i % 3 - 1) * span, -2.2f, 1f), Mathf.Clamp(centre.Spread + (i / 3 % 3 - 1) * span, -1f, 1f),
                            Mathf.Clamp(centre.Second + (i / 9 % 3 - 1) * span, -1f, 1f), Mathf.Clamp(centre.Third + (i / 27 % 3 - 1) * span, -1f, 1f));
                        float cost = Cost(t);
                        if (cost < best) { best = cost; bestThumb = t; }
                    }
                }
                fit[0] = bestThumb;
                Apply(new[] { fit, fit });
                defs[paperAt] = (defs[paperAt].name, new Def(fit[0], fit[1], fit[2], fit[3], fit[4]));
                if (report != null)
                {
                    Vector3 tipC = OnSheet(chain[0][2].position + chain[0][2].rotation * tips[0][0]);
                    float through = 0f, front = 0f;
                    foreach (Vector3 pt in Along(0, 0))
                    {
                        Vector3 c = OnSheet(pt);
                        if (c.x > 0f && c.z > 0f) through = Mathf.Max(through, 0.008f - c.y);
                    }
                    for (int f = 1; f < 5; f++)
                        foreach (Vector3 pt in Along(f, 0))
                        {
                            Vector3 c = OnSheet(pt);
                            if (c.x > 0f && c.z > 0f) front = Mathf.Max(front, c.y + thickP[f]);
                        }
                    report.AppendLine($"hand pose Paper fitted to the sheet: thumb {fit[0].First:F2}/{fit[0].Spread:F2}/{fit[0].Second:F2}/{fit[0].Third:F2} (cost {best:F2}), pad at {tipC.x * 100f:F1}, {tipC.z * 100f:F1} cm from the corner and {tipC.y * 1000f:F0} mm above the page, deepest thumb point {Mathf.Max(0f, through) * 1000f:F0} mm inside; fingers index {fit[1].First:F2}/{fit[1].Second:F2}/{fit[1].Third:F2} middle {fit[2].First:F2}/{fit[2].Second:F2}/{fit[2].Third:F2} ring {fit[3].First:F2}/{fit[3].Second:F2}/{fit[3].Third:F2} little {fit[4].First:F2}/{fit[4].Second:F2}/{fit[4].Third:F2}, furthest finger skin {front * 1000f:F0} mm past the back of the page");
                }
            }

            for (int p = 0; p < defs.Count; p++)
            {
                Def def = defs[p].def;
                var digits = new[] { def.Thumb, def.Index, def.Middle, def.Ring, def.Little };
                Apply(grasp != null && defs[p].name == HandPose.Grip.ToString() ? grasp : new[] { digits, digits });

                var data = new ViewArms.PoseData();
                for (int s = 0; s < 2; s++)
                {
                    var chains = new[] { arm[s].Thumb, arm[s].Index, arm[s].Middle, arm[s].Ring, arm[s].Little };
                    Quaternion[] into = s == 0 ? data.Left : data.Right;
                    for (int f = 0; f < 5; f++)
                        for (int j = 0; j < 3; j++)
                            into[f * 3 + j] = chains[f][j] != null ? chains[f][j].localRotation : Quaternion.identity;

                    if (arm[s].Hand == null || arm[s].Index[0] == null || arm[s].Middle[0] == null || arm[s].Little[0] == null || arm[s].Thumb[2] == null || arm[s].Index[2] == null) continue;
                    Quaternion frame = ViewArms.HandFrameOf(arm[s].Hand, arm[s].Index[0], arm[s].Middle[0], arm[s].Little[0], bodyUp, out _);
                    Vector3 back = frame * Vector3.up;
                    Vector3 thumbTip = arm[s].Thumb[2].position + arm[s].Thumb[2].rotation * tips[s][0];
                    Vector3 indexTip = arm[s].Index[2].position + arm[s].Index[2].rotation * tips[s][1];
                    // The palm-side skin under the first bone of the index finger.
                    Vector3 indexMid = arm[s].Index[0].position + frame * new Vector3(0f, -PaperSkin, 0.02f);
                    // Pinch: between the two pads. Paper: between the thumb and the side of the index finger.
                    bool paper = defs[p].name == HandPose.Paper.ToString();
                    Vector3 contact = paper ? indexMid : (thumbTip + indexTip) * 0.5f;
                    Vector3 local = Quaternion.Inverse(frame) * (contact - arm[s].Hand.position);
                    if (s == 0) data.LeftTool = local; else data.RightTool = local;
                    data.HasTool = true;
                    if (s == 0 && report != null)
                        report.AppendLine($"hand pose {defs[p].name}: thumb tip to index tip {Vector3.Distance(thumbTip, indexTip) * 100f:F1} cm, to the index finger's first bone {Vector3.Distance(thumbTip, indexMid) * 100f:F1} cm, contact at {local.x * 100f:F1}, {local.y * 100f:F1}, {local.z * 100f:F1} cm in the hand frame");
                }
                result[p] = data;
            }

            handler.Dispose();
            for (int i = 0; i < all.Length; i++) { all[i].localPosition = savedPos[i]; all[i].localRotation = savedRot[i]; }
            return result;
        }
    }
}
