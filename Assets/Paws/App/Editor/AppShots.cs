using UnityEngine;
using Paws.App.Shots;
using Paws.Core;
using Paws.Shared;

namespace Paws.App.Editor
{
    static class AppShots
    {
        static TableScene Make(int seats) { var t = new GameObject("Table").AddComponent<TableScene>(); t.Build(TableSession.Default(seats)); return t; }
        [PawsShot("app_fp_4")] static Camera Fp4() => Make(4).Cam.Camera;
        [PawsShot("app_fp_6")] static Camera Fp6() => Make(6).Cam.Camera;
        [PawsShot("app_over_5")] static Camera Over()
        {
            var t = Make(5); t.Cam.Camera.gameObject.SetActive(false);
            var c = new GameObject("Shot").AddComponent<Camera>(); c.transform.position = new Vector3(1.6f, 2.0f, -2.0f); c.transform.LookAt(new Vector3(0, .8f, 0)); c.fieldOfView = 50; c.clearFlags = CameraClearFlags.SolidColor; c.backgroundColor = new Color(.08f, .09f, .13f); return c;
        }
    }
}
