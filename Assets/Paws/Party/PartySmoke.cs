using System.Linq;
using Paws.Core;
using Paws.Hands;
using Paws.Shared;
using Paws.World;
using UnityEngine;

namespace Paws.Party
{
    /// <summary>小游戏桌上的“抽一口烟”：面前一只烟灰缸，抽的时候只接管右手，左手的牌和出牌的计时都照常。
    /// 每个人 AddComponent 一个、Init 一次、每帧 Step；桌面说谁又抽了一口，就叫谁 StartPuff。</summary>
    [ExecuteAlways]
    public sealed class PartySmoke : MonoBehaviour
    {
        /// <summary>抽一口从头到尾多久。裁判那边两口之间也至少隔这么久。</summary>
        public const float Seconds = 3.4f;
        PartyBody body;
        CigaretteView cigarette;
        HandPoses.CigGrip grip;
        int index, middle;
        float elapsed = Seconds;
        bool lit;
        public bool Busy => elapsed < Seconds;
        public int Puffs => cigarette.LivePuffs;

        public void Init(PartyBody owner)
        {
            body = owner;
            var rig = owner.Rig;
            var arm = rig.Arm(HandSide.Right);
            Vector3 Finger(int i) => arm.Palm.InverseTransformPoint(arm.Fingers[i].position);
            var order = Enumerable.Range(0,Mathf.Min(4,arm.Fingers.Length)).OrderBy(i=>Finger(i).x).ToArray();
            grip = new HandPoses.CigGrip { Point=Vector3.forward*.07f, Dir=Vector3.up };
            if (order.Length>=2)
            {
                index=order[0];
                middle=order[1];
                grip.Point=(Finger(index)+Finger(middle))*.5f+Vector3.forward*.036f;
            }
            var ash=SeatMetrics.Ashtray;
            var tray=Prim.Node("Ashtray",rig.Seat(),new Vector3(ash.x,SeatMetrics.TableTop,ash.z),Quaternion.Euler(0,-ash.x*80,0));
            Shapes.Put("Dish",tray,Shapes.Turned("PartyTray",42,true,true,
                new Vector3(.031f,0),new Vector3(.037f,0,.004f),new Vector3(.0425f,.019f,.006f),
                new Vector3(.035f,.019f,.003f),new Vector3(.029f,.006f,.005f),new Vector3(.020f,.006f)),PawsMat.Lit("#5D8090",.5f));
            Shapes.Put("Ash",tray,Shapes.Turned("Ash",32,false,true,new Vector3(.027f,0),new Vector3(.025f,.0015f)),
                PawsMat.Lit("#2A2630",0),Vector3.up*.006f,shadow:false);
            cigarette=new CigaretteView(new HandsSetup { Rig=rig, IsLocal=owner.Mine });
            cigarette.Set(cigarette.Resting(rig),Pose.identity,0,false,0);
        }

        void OnDestroy() => cigarette?.Dispose();
        public void StartPuff() => elapsed=0;
        static float Ease(float x) => Mathf.SmoothStep(0,1,x);

        public void Step(float dt)
        {
            cigarette.Tick(dt);
            if (!Busy) return;
            var rig=body.Rig;
            var root=rig.Root;
            var arm=rig.Arm(HandSide.Right);
            var mouth=rig.Anchor(RigAnchor.Mouth);
            float before=elapsed;
            elapsed+=dt;
            const float up=HandTiming.DropAt, blow=up+HandsTuning.Inhale+.22f;
            float way=Mathf.Clamp01(Mathf.Min(elapsed/up,(Seconds-elapsed)/HandTiming.ReturnSeconds));
            float held=elapsed-up;
            var points=new BodyPoints {
                Fan=root.InverseTransformPoint(rig.Anchor(RigAnchor.Fan).position)-Vector3.right*HandsTuning.FanLeft,
                Mouth=root.InverseTransformPoint(mouth.position), Ashtray=SeatMetrics.Ashtray
            };
            var rest=HandPoses.Slap(0);
            rest.Curl=10;
            var pose=HandPoses.Evaluate(HandAction.Smoke,way,points,rest,grip);
            pose=HandPoses.Away(pose,Ease((held-HandsTuning.Inhale)/.35f)*Ease((way-.78f)/.22f));
            if (body.Mine) pose.Pos+=HandsTuning.OwnSmokeShift*Ease((way-.55f)/.45f);
            ArmIk.Solve(arm,root.TransformPoint(pose.Pos),root.rotation*pose.Rot,root.rotation*pose.Pole);
            // PartyBody 每帧先还原手指，在此基础上只补夹烟的弯曲量。
            for (int i=0;i<arm.Fingers.Length;i++)
            {
                float curl=i==index?5:i==middle?9:i==4?HandsTuning.ThumbSmoke:52;
                float delta=curl-(i==4?HandsTuning.ThumbRest:rest.Curl);
                arm.Fingers[i].localRotation*=Quaternion.Euler(delta*Ease(way/HandsTuning.CigFrom),0,0);
            }
            var palm=arm.Palm;
            var inHand=new Pose(palm.TransformPoint(grip.Point),palm.rotation*Quaternion.LookRotation(grip.Dir,Vector3.back));
            float take=Ease((way-HandsTuning.CigFrom)/(HandsTuning.CigTo-HandsTuning.CigFrom));
            float heat=Ease(held/.25f)*Ease((HandsTuning.Inhale-held)/.15f);
            lit|=held>=0;
            cigarette.Set(cigarette.Resting(rig),inHand,take,lit,heat);
            if (before<blow && elapsed>=blow)
                cigarette.Exhale(mouth.position+root.forward*.012f,(root.forward+Vector3.up*.06f).normalized);
        }
    }
}
