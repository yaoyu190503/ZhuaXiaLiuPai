using System;
namespace Paws.App.Shots
{
    /// <summary>标在“无参数、返回 Camera 的静态方法”上。截图工具会先开一个空场景，再调用它，拍成 Shots/名字.png。</summary>
    [AttributeUsage(AttributeTargets.Method)]
    public sealed class PawsShotAttribute : Attribute
    {
        public readonly string Name; public int Width = 1280, Height = 720;
        public PawsShotAttribute(string name) { Name = name; }
    }
}
