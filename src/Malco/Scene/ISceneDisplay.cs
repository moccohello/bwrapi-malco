using BwrApi.Native;

namespace Malco.Scene
{
    internal interface ISceneDisplay
    {
        BwrSource Sources(SceneSettings settings);

        void Build(SceneInput input, SceneCanvas canvas);
    }

    internal readonly struct SceneTint
    {
        public SceneTint(ulong unit, int level)
        {
            Unit = unit;
            Level = level;
        }

        public ulong Unit { get; }
        public int Level { get; }
    }
}
