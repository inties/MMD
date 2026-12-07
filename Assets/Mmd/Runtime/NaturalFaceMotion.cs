// Owns three unanimated face shapes and the unmapped PMX eye bones after body animation.
using UnityEngine;

namespace MmdStudio
{
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(300)]
    public class NaturalFaceMotion : MonoBehaviour
    {
        public Animator animator;
        public SkinnedMeshRenderer face;
        public Transform head, leftEye, rightEye;
        public Vector2 blinkInterval = new Vector2(2.6f, 5.5f);
        [Range(0, 1)] public float doubleBlinkChance = 0.12f;
        [Range(0, 25)] public float smileWeight = 10;
        [Range(0, 15)] public float browWeight = 5;
        public Vector2 gazeDegrees = new Vector2(5, 2.5f);
        public int randomSeed = 73;

        public float Blink01 { get; private set; }
        public float Expression01 { get; private set; }
        public Vector2 GazeAngles { get; private set; }
        public bool GazeEnabled { get; private set; }
        public int BlinkCount { get; private set; }

        System.Random random;
        int blinkIndex = -1, smileIndex = -1, browIndex = -1;
        float baseBlink, baseSmile, baseBrow;
        Quaternion leftRest, rightRest;
        float blinkWait, blinkTime, expressionWait, gazeWait;
        float expressionTarget, expressionVelocity;
        Vector2 gazeTarget, gazeVelocity;
        bool bound, blinking, secondBlink;

        void OnEnable() => Rebind();
        void OnDisable() => Restore();

        // Disable before replacing references, then rebind before playback resumes.
        public bool Rebind()
        {
            Restore();
            if (!animator) animator = GetComponent<Animator>();
            if (!animator) animator = GetComponentInParent<Animator>();
            if (!animator) return false;

            if (!face)
                foreach (var skin in animator.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                    if (skin.sharedMesh && skin.sharedMesh.GetBlendShapeIndex("まばたき") >= 0)
                    {
                        face = skin;
                        break;
                    }
            if (!face || !face.sharedMesh)
            {
                Debug.LogWarning("NaturalFaceMotion: no PMX face mesh with まばたき was found.", this);
                return false;
            }

            blinkIndex = face.sharedMesh.GetBlendShapeIndex("まばたき");
            smileIndex = face.sharedMesh.GetBlendShapeIndex("口角上げ");
            browIndex = face.sharedMesh.GetBlendShapeIndex("にこり");
            baseBlink = ReadShape(blinkIndex);
            baseSmile = ReadShape(smileIndex);
            baseBrow = ReadShape(browIndex);

            foreach (var bone in animator.GetComponentsInChildren<Transform>(true))
            {
                if (!head && bone.name == "頭") head = bone;
                if (!leftEye && bone.name == "左目") leftEye = bone;
                if (!rightEye && bone.name == "右目") rightEye = bone;
            }
            GazeEnabled = head && leftEye && rightEye;
            // Humanoid eyes belong to Animator. The current PMX avatar deliberately leaves them unmapped.
            if (GazeEnabled && animator.isHuman &&
                (animator.GetBoneTransform(HumanBodyBones.LeftEye) == leftEye ||
                 animator.GetBoneTransform(HumanBodyBones.RightEye) == rightEye))
            {
                GazeEnabled = false;
                Debug.LogWarning("NaturalFaceMotion: Animator owns the mapped eyes; procedural gaze is disabled.", this);
            }
            if (GazeEnabled)
            {
                leftRest = leftEye.localRotation;
                rightRest = rightEye.localRotation;
            }

            random = new System.Random(randomSeed);
            blinkWait = Range(1.2f, 2);
            blinkTime = expressionWait = gazeWait = 0;
            expressionTarget = expressionVelocity = 0;
            gazeTarget = gazeVelocity = GazeAngles = Vector2.zero;
            Blink01 = Expression01 = 0;
            BlinkCount = 0;
            blinking = secondBlink = false;
            bound = true;
            return true;
        }

        void LateUpdate()
        {
            if (!bound || !face) return;
            float dt = Time.deltaTime;
            if (dt <= 0) return;
            UpdateBlink(dt);

            expressionWait -= dt;
            if (expressionWait <= 0)
            {
                expressionTarget = Range(0.15f, 1);
                expressionWait = Range(3, 6);
            }
            Expression01 = Mathf.SmoothDamp(Expression01, expressionTarget, ref expressionVelocity, 0.9f, Mathf.Infinity, dt);
            WriteShape(blinkIndex, Mathf.Lerp(baseBlink, 100, Blink01));
            WriteShape(smileIndex, baseSmile + smileWeight * Expression01);
            WriteShape(browIndex, baseBrow + browWeight * Expression01);

            if (!GazeEnabled) return;
            gazeWait -= dt;
            if (gazeWait <= 0)
            {
                gazeTarget = new Vector2(Range(-1, 1) * gazeDegrees.x, Range(-1, 1) * gazeDegrees.y);
                gazeWait = Range(1.4f, 3.4f);
            }
            GazeAngles = Vector2.SmoothDamp(GazeAngles, gazeTarget, ref gazeVelocity, 0.22f, Mathf.Infinity, dt);
            ApplyEye(leftEye, leftRest);
            ApplyEye(rightEye, rightRest);
        }

        void UpdateBlink(float dt)
        {
            if (!blinking)
            {
                blinkWait -= dt;
                if (blinkWait > 0) return;
                blinking = true;
                blinkTime = 0;
                BlinkCount++;
            }
            blinkTime += dt;
            const float close = 0.055f, hold = 0.025f, open = 0.11f;
            if (blinkTime < close)
                Blink01 = Mathf.SmoothStep(0, 1, blinkTime / close);
            else if (blinkTime < close + hold)
                Blink01 = 1;
            else
                Blink01 = 1 - Mathf.SmoothStep(0, 1, (blinkTime - close - hold) / open);
            if (blinkTime < close + hold + open) return;

            Blink01 = 0;
            blinking = false;
            bool repeat = !secondBlink && random.NextDouble() < doubleBlinkChance;
            secondBlink = repeat;
            blinkWait = repeat ? 0.13f : Range(Mathf.Max(0.5f, blinkInterval.x), Mathf.Max(0.5f, Mathf.Max(blinkInterval.x, blinkInterval.y)));
        }

        // PMX eyes have a 90-degree local basis; rotate around head axes, not their local Euler axes.
        void ApplyEye(Transform eye, Quaternion rest)
        {
            var parent = eye.parent;
            var up = parent ? parent.InverseTransformDirection(head.up) : head.up;
            var right = parent ? parent.InverseTransformDirection(head.right) : head.right;
            eye.localRotation = Quaternion.AngleAxis(GazeAngles.x, up) * Quaternion.AngleAxis(-GazeAngles.y, right) * rest;
        }

        float Range(float min, float max) => Mathf.Lerp(min, max, (float)random.NextDouble());
        float ReadShape(int index) => index < 0 ? 0 : face.GetBlendShapeWeight(index);
        void WriteShape(int index, float value)
        {
            if (index >= 0) face.SetBlendShapeWeight(index, Mathf.Clamp(value, 0, 100));
        }

        void Restore()
        {
            if (!bound) return;
            if (face)
            {
                WriteShape(blinkIndex, baseBlink);
                WriteShape(smileIndex, baseSmile);
                WriteShape(browIndex, baseBrow);
            }
            if (GazeEnabled)
            {
                if (leftEye) leftEye.localRotation = leftRest;
                if (rightEye) rightEye.localRotation = rightRest;
            }
            bound = false;
            GazeEnabled = false;
            Blink01 = Expression01 = 0;
            GazeAngles = Vector2.zero;
        }
    }
}
