using Opti.Game.Config;
using UnityEngine;

namespace Opti.Game.Vfx
{
    public interface IVfxService
    {
        void Play(VfxKind kind, Vector3 position);
        void Play(VfxKind kind, Vector3 position, Quaternion rotation);
    }
}
