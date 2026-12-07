using System.Linq;
using UnityEngine;

namespace DeepSeaDive.Game
{
    // Picks the hand clip (GDD 17.6, 21.2). The arm radar is lowered by playing lihat_radar backwards. A weapon rests
    // in the closed hand at the first frame of its attack clip.
    public class PlayerHands : MonoBehaviour
    {
        // The knife in "serang_pisau" frame 0 as placed in Weapon Asset/weapon_preview_pegangan.blend, in the model's space.
        static readonly Vector3 HandleAt = new Vector3(0.092f, -0.013f, 0.076f);
        static readonly Quaternion HandleTurn = Quaternion.LookRotation(new Vector3(-0.385f, 0.76f, 0.524f), new Vector3(-0.923f, -0.317f, -0.218f));

        Vector3 handleOffset;
        Quaternion handleTurn;
        public GameDirector game;
        Animator animator;
        Transform grip, leftGrip, leftTip, rightTip, leftArm, rightArm;      // the right hand and both middle fingers, if the model has them
        string playing;
        float radar, radarLength = 0.5f, once;

        public Transform Gun { get; set; }      // the practice harpoon of the shooting range
        public string Clip => playing;
        // Walking bob: x swings from side to side (-1..1), y is the dip (0..1, deepest on the footstep). Zero at rest.
        public Vector2 Sway => new Vector2(Mathf.Sin(stride), Mathf.Abs(Mathf.Cos(stride))) * walking;
        Transform model;
        Vector3 rest, lag;      // lag: the hands trail a swim, up to 2.5 cm
        float stride, walking, swimRate = 1;

        public void Bind(Animator hands, Transform root)
        {
            model = root;
            rest = root.localPosition;
            animator = hands;
            animator.applyRootMotion = false;
            Transform Bone(string name) => hands.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == name);
            grip = Bone("RightHand");
            leftGrip = Bone("LeftHand");
            leftTip = Bone("LeftMiddle2");
            rightTip = Bone("RightMiddle2");
            leftArm = Bone("LeftLowerArm");
            rightArm = Bone("RightLowerArm");
            var clips = animator.runtimeAnimatorController.animationClips;
            var look = clips.FirstOrDefault(c => c.name == "lihat_radar");
            if (look) radarLength = Mathf.Max(0.2f, look.length);
            var knife = clips.FirstOrDefault(c => c.name == "serang_pisau");
            if (!knife || !grip) return;
            knife.SampleAnimation(hands.gameObject, 0);
            var rig = hands.transform;
            var toHand = Quaternion.Inverse(grip.rotation);
            handleOffset = toHand * (rig.TransformPoint(HandleAt) - grip.position);
            handleTurn = toHand * rig.rotation * HandleTurn;
        }

        public void ResetState()
        {
            radar = once = stride = walking = 0;
            lag = Vector3.zero;
            if (model) model.localPosition = rest;
            Gun = null;
            playing = null;
        }

        public void Show(bool visible)
        {
            if (animator.gameObject.activeSelf == visible) return;
            animator.gameObject.SetActive(visible);
            playing = null;
        }

        public void Once(string clip, float seconds = 0.6f, float blend = 0.15f)
        {
            if (string.IsNullOrEmpty(clip) || !animator.gameObject.activeInHierarchy) return;
            once = seconds;
            playing = null;
            Play(clip, blend);
        }

        public void CancelAction()
        {
            once = 0;
        }

        // A weapon sits in the fist; another one-handed item follows the right hand, so it swings with the attack clips; a two-handed one sits between
        // the fingers of both hands (and stays put while the left arm is away showing the radar).
        void LateUpdate()
        {
            Pose();
            if (Gun && grip)
            {
                var camera = game.view.transform;
                Gun.SetPositionAndRotation(grip.position + camera.TransformVector(new Vector3(0.03f, -0.025f, 0.07f)), camera.rotation);
                return;
            }
            var item = game.inventory.Held;
            if (!grip || !leftTip || !rightTip || !item || !animator.gameObject.activeInHierarchy) return;
            var view = game.view.transform;
            if (item.data.id == "util_scooter" && leftGrip)
            {
                PoseScooter(item, view);
                return;
            }
            if (item.data.twoHanded && radar > 0) return;
            if (item.data.id == "util_flare")
            {
                item.transform.rotation = grip.rotation * handleTurn * Quaternion.Euler(0, 8, -12);
                var center = grip.position + view.TransformVector(new Vector3(-0.015f, 0.045f, 0.055f));
                item.transform.position += center - item.Bounds.center;
                return;
            }
            if (!item.data.twoHanded && item.data.damage > 0)
            {
                item.transform.rotation = grip.rotation * handleTurn;
                item.transform.position = grip.position + grip.rotation * handleOffset - item.transform.TransformVector(item.GripPoint);
                return;
            }
            var wanted = item.data.twoHanded
                ? (leftTip.position + rightTip.position) / 2 + view.TransformVector(new Vector3(0, -0.02f, 0))
                : grip.position + view.TransformVector(new Vector3(-0.01f, 0.02f, 0.09f));
            item.transform.position += wanted - item.Bounds.center;
        }

        // Anchor the scooter's own rear grips to the palms in its authored two-hand clip.
        static readonly Vector3 ScooterGripCenter = new Vector3(0, 0.037f, -0.38f);
        const float ScooterGripSpan = 0.24f;

        void PoseScooter(WorldItem item, Transform view)
        {
            bool visible = radar <= 0 && !game.ui.Hud.RadarOpen && !game.player.Climbing;
            if (item.gameObject.activeSelf != visible) item.gameObject.SetActive(visible);
            if (!visible) return;
            var left = Vector3.Lerp(leftGrip.position, leftTip.position, 0.52f);
            var right = Vector3.Lerp(grip.position, rightTip.position, 0.52f);
            var across = right - left;
            if (across.sqrMagnitude < 0.01f) return;
            var rotation = Quaternion.LookRotation(Vector3.Cross(across, view.up), view.up) * Quaternion.Euler(15, 0, 0);
            float scale = across.magnitude / ScooterGripSpan;
            item.transform.localScale = Vector3.one * scale;
            item.transform.SetPositionAndRotation((left + right) * 0.5f - rotation * (ScooterGripCenter * scale), rotation);
        }

        // Like the hands of Subnautica: open and apart in the lower corners of the view, and a swim that paddles the arms in turn.
        // Turned about the camera's own axes on top of the clip, so it does not depend on how the bones are laid out.
        float spread, paddle, strokeAt;
        void Pose()
        {
            if (!leftArm || !rightArm || !animator.gameObject.activeInHierarchy) return;
            if (playing == "scooter") { spread = paddle = 0; return; }
            // A weapon in the closed right hand stays put; the free left hand still opens and paddles.
            bool armed = playing != null && playing.EndsWith(" rest") && !Gun && radar <= 0;
            bool free = playing == "idle" || playing == "renang" || armed;
            bool swim = playing == "renang" || armed && game.player.Swimming;
            float rightHand = armed ? 0 : 1;
            spread = Mathf.MoveTowards(spread, free ? 1 : 0, Time.deltaTime * 4);
            paddle = Mathf.MoveTowards(paddle, swim ? (game.player.Moving ? 1 : 0.35f) : 0, Time.deltaTime * 3);
            if (swim) strokeAt += Time.deltaTime * (game.player.Fast ? 6.5f : game.player.Moving ? 4f : 1.8f);
            var view = game.view.transform;
            float pull = Mathf.Sin(strokeAt) * 22 * paddle, push = Mathf.Sin(strokeAt + Mathf.PI) * 22 * paddle;
            leftArm.rotation = Quaternion.AngleAxis(-22 * spread, view.up) * Quaternion.AngleAxis(pull, view.right) * Quaternion.AngleAxis(-pull * 0.4f, view.up) * leftArm.rotation;
            rightArm.rotation = Quaternion.AngleAxis(22 * spread * rightHand, view.up) * Quaternion.AngleAxis(push * rightHand, view.right) * Quaternion.AngleAxis(-push * 0.4f * rightHand, view.up) * rightArm.rotation;
        }

        public void Tick(float dt)
        {
            if (!animator.gameObject.activeInHierarchy) return;
            Bob(dt);
            bool open = game.ui.Hud.RadarOpen;
            if (open ? radar < 1 : radar > 0)
            {
                radar = Mathf.Clamp01(radar + (open ? dt : -dt) / radarLength);
                animator.speed = 0;
                playing = "lihat_radar";
                animator.Play("lihat_radar", 0, Mathf.Min(radar, 0.999f));
                once = 0;
                return;
            }
            animator.speed = 1;
            if (open) { Play("radar_tahan"); return; }
            if ((once -= dt) > 0) return;
            if (Gun) { Rest("tembak"); return; }
            var held = game.inventory.Held;
            if (held && held.data.id == "util_scooter" && !game.player.Climbing) { Play("scooter", 0.12f); return; }
            if (held && held.data.id == "util_flare") { Rest("lempar_flare"); return; }
            if (held && !held.data.twoHanded && held.data.damage > 0) { Rest(held.data.handClip); return; }
            var player = game.player;
            string clip = game.inventory.twoHanded ? "bawa_2tangan" : player.Swimming ? "renang" : "idle";
            Play(clip);
            if (clip == "renang") SwimStroke(dt);
        }

        // The swim clip runs slow when treading, a bit faster on a slow swim and quicker with Shift.
        void SwimStroke(float dt)
        {
            float target = !game.player.Moving ? 0.35f : game.player.Fast ? 1.6f : 0.7f;
            swimRate = Mathf.Lerp(swimRate, target, 1 - Mathf.Exp(-4 * dt));
            animator.speed = swimRate;
        }

        void Bob(float dt)
        {
            bool steps = game.player.Moving && !game.player.Swimming && !game.player.Airborne;     // swimming has its own clip
            walking = Mathf.MoveTowards(walking, steps ? 1 : 0, dt * 5);
            stride = walking > 0 ? stride + dt * Mathf.PI / game.player.StepTime : 0;
            var sway = Sway;
            // Against the swim, at most 2.5 cm at top speed, smoothed; zero at rest.
            var drag = game.player.Swimming ? game.player.SwimVelocity : Vector3.zero;
            if (model.parent) drag = model.parent.InverseTransformDirection(drag);
            var wanted = Vector3.ClampMagnitude(-drag * (0.025f / game.data.swimSpeed), 0.025f);
            lag = Vector3.Lerp(lag, wanted, 1 - Mathf.Exp(-6 * dt));
            model.localPosition = rest + new Vector3(sway.x * 0.035f, -sway.y * 0.035f, 0) + lag;
        }

        void Rest(string clip)
        {
            animator.speed = 0;
            if (playing == clip + " rest") return;
            playing = clip + " rest";
            animator.Play(clip, 0, 0);
        }

        void Play(string clip, float blend = 0.15f)
        {
            if (playing == clip) return;
            playing = clip;
            animator.speed = 1;
            animator.CrossFadeInFixedTime(clip, blend, 0, 0);
        }
    }
}
