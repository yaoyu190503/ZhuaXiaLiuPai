using System.Linq;
using Paws.Core;
using Paws.Hands;
using Paws.Shared;
using Paws.World;
using UnityEngine;

namespace Paws.Party
{
    /// <summary>小游戏桌上抽烟的样子：面前一只烟灰缸，按着就把烟举到嘴边，一口接一口；松开就吐掉这口、放回去。
    /// 只接管右手，左手的牌和出牌的计时都照常。PartyRoom 给每个人都装好了，小游戏不用管。</summary>
    [ExecuteAlways]
    public sealed class PartySmoke : MonoBehaviour
    {
        /// <summary>拿起来举到嘴边要多久，单位秒。</summary>
        const float Lift = .9f;
        PartyBody body;
        CigaretteView cigarette;
        HandPoses.CigGrip grip;
        int index, middle;
        /// <summary>way 举到嘴边几成；over 在嘴边多久了；away 吸完拿开几成；lungs 这一口吸了多久。</summary>
        float way, over, away, lungs;
        bool lit;
        /// <summary>按着没有。</summary>
        public bool Smoking { get; set; }
        /// <summary>手还没放回去。</summary>
        public bool Busy => way > 0;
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
        static float Ease(float x) => Mathf.SmoothStep(0,1,x);
        /// <summary>吸完拿开一会儿，再举回嘴边。节奏和《爪下留牌》牌桌上的一样。</summary>
        static float AwayAt(float t) => Ease((t-HandsTuning.Inhale)/.5f)*(1-Ease((t-HandsTuning.SmokeLoop+.75f)/.75f));

        /// <summary>手又被别的动作带走了（揍人），把烟重新放回手里。</summary>
        public void Follow()
        {
            if (!Busy) return;
            var palm=body.Rig.Arm(HandSide.Right).Palm;
            var inHand=new Pose(palm.TransformPoint(grip.Point),palm.rotation*Quaternion.LookRotation(grip.Dir,Vector3.back));
            cigarette.Set(cigarette.Resting(body.Rig),inHand,taken,lit,hot);
        }
        float taken, hot;

        public void Step(float dt)
        {
            cigarette.Tick(dt);
            if (!Smoking && !Busy) return;
            var rig=body.Rig;
            var root=rig.Root;
            var arm=rig.Arm(HandSide.Right);
            var mouth=rig.Anchor(RigAnchor.Mouth);
            way=Mathf.MoveTowards(way,Smoking?1:0,dt/(Smoking?Lift:HandTiming.ReturnSeconds));
            bool there=Smoking && way>=1;
            if (there) { over+=dt; away=Mathf.MoveTowards(away,AwayAt(over%HandsTuning.SmokeLoop),dt*4); }
            else if (Smoking) { over=0; away=Mathf.MoveTowards(away,0,dt*3); }
            else if (way<=0) away=0;
            float t=over%HandsTuning.SmokeLoop;
            bool inhaling=there && t<HandsTuning.Inhale;
            if (inhaling) lungs+=dt;
            var points=new BodyPoints {
                Fan=root.InverseTransformPoint(rig.Anchor(RigAnchor.Fan).position)-Vector3.right*HandsTuning.FanLeft,
                Mouth=root.InverseTransformPoint(mouth.position), Ashtray=SeatMetrics.Ashtray
            };
            var rest=HandPoses.Slap(0);
            rest.Curl=10;
            var pose=HandPoses.Evaluate(HandAction.Smoke,way,points,rest,grip);
            pose=HandPoses.Away(pose,away*way);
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
            float heat=inhaling ? Ease(t/.25f)*Ease((HandsTuning.Inhale-t)/.15f) : 0;
            lit|=there;
            taken=take;
            hot=heat;
            cigarette.Set(cigarette.Resting(rig),inHand,take,lit,heat);
            // 拿开以后吐；吸到一半松开，也把这半口吐掉
            if (!Smoking && lungs<=.25f) lungs=0;
            if (lungs>.25f && (!Smoking || t>HandsTuning.Inhale+.4f))
            {
                lungs=0;
                cigarette.Exhale(mouth.position+root.forward*.012f,(root.forward+Vector3.up*.06f).normalized);
            }
        }
    }
}
