using Project.Demo;
using Project.Networking;
using Zenject;

namespace Project.Installers
{
    public class ProjectSceneInstaller : MonoInstaller
    {
        public override void InstallBindings()
        {
            Container.BindInterfacesAndSelfTo<NetworkMessageBus>().AsSingle();
            Container.BindInterfacesTo<HelloClientController>().AsSingle();
            Container.BindInterfacesTo<HelloServerController>().AsSingle();
        }
    }
}
