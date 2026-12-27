using System.Collections.Generic;
using Paws.Core;
using Paws.Party;
using Paws.Shared;
using Paws.World;
using UnityEngine;

namespace Paws.Games.Holdem
{
    // 每台机器上只摆一个架子，沿用主桌牌架的坐标：Y 指向看牌的人，Z 指向牌顶。
    sealed class HoldemStand
    {
        const float Scale = 1.04f, W = Felt21.CardW * Scale, H = Felt21.CardH * Scale;
        const float Pitch = W + .010f, Width = 4 * Pitch + W + .034f, Height = H + .036f;
        const float FlipTime = .35f;
        readonly Transform[] cards = new Transform[5];
        readonly float[] flips = new float[5];
        int hand, count;

        public HoldemStand(Transform table, Vector3 center, float yaw)
        {
            var root = Prim.Node("HoldemStand", table, center, Quaternion.Euler(0,yaw,0) * Quaternion.Euler(-62,0,0));
            var wood = PawsMat.Lit("#5A3324", .3f);
            var brass = PawsMat.Lit("#C9963F", .5f);
            var felt = PawsMat.Lit("#2C4A41", .05f);
            var dark = PawsMat.Lit("#301F22", .2f);
            Shapes.Put("Board",root,Shapes.Block(Width,.019f,Height,.016f,.004f),wood,new Vector3(0,-.023f,0));
            Shapes.Put("Inlay",root,Shapes.Block(Width-.014f,.002f,Height-.014f,.012f,.0006f),brass,new Vector3(0,-.0038f,0));
            Shapes.Put("Felt",root,Shapes.Block(Width-.019f,.002f,Height-.019f,.010f,.0006f),felt,new Vector3(0,-.0018f,0));
            Shapes.Put("Ledge",root,Shapes.Block(Width,.032f,.012f,.004f,.002f),wood,new Vector3(0,-.009f,-Height/2+.003f));
            Shapes.Put("Trim",root,Shapes.Block(Width-.028f,.002f,.004f,.001f,.0005f),brass,new Vector3(0,.022f,-Height/2+.003f));
            for (int i=-1; i<=1; i+=2)
            {
                var top = new Vector3(i*Width*.37f,-.020f,Height*.25f);
                var foot = root.TransformPoint(top);
                foot.y = table.TransformPoint(Vector3.up*(SeatMetrics.TableTop+.009f)).y;
                Prim.Limb("Leg",root,top,root.InverseTransformPoint(foot),.011f,wood);
                var forward = Vector3.ProjectOnPlane(root.forward,Vector3.up).normalized;
                Prim.Limb("Foot",root,root.InverseTransformPoint(foot-forward*.15f),
                    root.InverseTransformPoint(foot+forward*.028f),.009f,dark);
            }
            for (int i=0; i<5; i++)
            {
                Shapes.Put("Slot",root,Shapes.Block(W+.004f,.001f,H+.004f,.007f,.0003f),dark,new Vector3((i-2)*Pitch,0,0));
                cards[i]=PokerLook.Make(Poker.Hidden,root);
                cards[i].localScale=Vector3.one*Scale;
                Light(i);
                flips[i]=1;
                Place(i,1);
            }
        }

        public void Show(int nextHand, IReadOnlyList<int> board, bool animate)
        {
            if (nextHand!=hand)
            {
                hand=nextHand;
                count=0;
                for (int i=0;i<5;i++)
                {
                    PokerLook.Show(cards[i],Poker.Hidden);
                    Light(i);
                    flips[i]=1;
                    Place(i,1);
                }
            }
            for (int i=count;i<board.Count;i++)
            {
                PokerLook.Show(cards[i],board[i]);
                Light(i);
                flips[i]=animate ? -(i-count)*.26f : 1;
                Place(i,Mathf.Max(0,flips[i]));
            }
            count=board.Count;
        }

        public void Step(float dt)
        {
            for(int i=0;i<count;i++)
            {
                if (flips[i]>=1) continue;
                flips[i]=Mathf.Min(1,flips[i]+dt/FlipTime);
                Place(i,Mathf.Max(0,flips[i]));
            }
        }

        // 牌斜立着，吊灯照不满，提亮一点才和手里的牌一样清楚
        void Light(int i)
        {
            var lit=new MaterialPropertyBlock();
            lit.SetColor("_BaseColor",new Color(1.28f,1.26f,1.22f));
            var r=cards[i].GetComponent<MeshRenderer>();
            for (int k=0;k<r.sharedMaterials.Length;k++) r.SetPropertyBlock(lit,k);
        }

        // 翻转时把整张牌向前抬，确保靠近木板的那条边也不会穿进去。
        void Place(int i, float t)
        {
            float angle = 180*(1-Mathf.SmoothStep(0,1,t));
            float lift = W*.51f*Mathf.Sin(angle*Mathf.Deg2Rad);
            cards[i].localPosition=new Vector3((i-2)*Pitch,.0025f+lift,0);
            cards[i].localRotation=Quaternion.AngleAxis(angle,Vector3.forward);
        }
    }
}
