using Chamados.Application.UnitTests.Fakes.Behaviors;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Chamados.Application.UnitTests.Routing.ModuloA
{
    public sealed record MensagemA;

    namespace Interno
    {
        public sealed record MensagemFilhaA;
    }
}

namespace Chamados.Application.UnitTests.Routing.ModuloB
{
    public sealed record MensagemB;
}

namespace Chamados.Application.UnitTests.Routing.SemRota
{
    public sealed record MensagemOrfa;
}

namespace Chamados.Application.UnitTests.Routing
{
    using Chamados.Application.UnitTests.Routing.ModuloA;
    using Chamados.Application.UnitTests.Routing.ModuloA.Interno;
    using Chamados.Application.UnitTests.Routing.ModuloB;
    using Chamados.Application.UnitTests.Routing.SemRota;

    /// <summary>
    /// Portas resolvidas pelo contexto dono da mensagem, decidido pelo namespace da mensagem
    /// (Commands.X/Queries.X), já que Chamados e Catálogo agora dividem o mesmo assembly.
    /// </summary>
    public class ModuleRouterTests
    {
        private sealed class UnitOfWorkA : IUnitOfWork
        {
            public Task<int> SaveChangesAsync(CancellationToken cancellationToken) => Task.FromResult(0);
            public void DiscardChanges() { }
        }

        private sealed class UnitOfWorkB : IUnitOfWork
        {
            public Task<int> SaveChangesAsync(CancellationToken cancellationToken) => Task.FromResult(0);
            public void DiscardChanges() { }
        }

        private static readonly string NamespaceA = typeof(MensagemA).Namespace!;
        private static readonly string NamespaceB = typeof(MensagemB).Namespace!;

        private static ServiceProvider Container(bool registrarB = true)
        {
            var services = new ServiceCollection();
            services.AddApplication();
            services.AddModuleRoute("A", NamespaceA);
            services.AddKeyedScoped<IUnitOfWork, UnitOfWorkA>("A");
            if (registrarB)
            {
                services.AddModuleRoute("B", NamespaceB);
                services.AddKeyedScoped<IUnitOfWork, UnitOfWorkB>("B");
            }

            return services.BuildServiceProvider();
        }

        [Fact]
        public void Cada_mensagem_recebe_o_IUnitOfWork_do_proprio_contexto()
        {
            using var provider = Container();
            using var scope = provider.CreateScope();
            var unitsOfWork = scope.ServiceProvider.GetRequiredService<IModuleService<IUnitOfWork>>();

            Assert.IsType<UnitOfWorkA>(unitsOfWork.For(typeof(MensagemA)));
            Assert.IsType<UnitOfWorkB>(unitsOfWork.For(typeof(MensagemB)));
        }

        [Fact]
        public void Namespace_filho_e_roteado_ao_contexto_do_namespace_pai()
        {
            using var provider = Container();
            using var scope = provider.CreateScope();
            var unitsOfWork = scope.ServiceProvider.GetRequiredService<IModuleService<IUnitOfWork>>();

            Assert.IsType<UnitOfWorkA>(unitsOfWork.For(typeof(MensagemFilhaA)));
        }

        [Fact]
        public void Mensagem_de_namespace_sem_rota_falha_alto()
        {
            using var provider = Container(registrarB: false);
            using var scope = provider.CreateScope();
            var unitsOfWork = scope.ServiceProvider.GetRequiredService<IModuleService<IUnitOfWork>>();

            var erro = Assert.Throws<InvalidOperationException>(() => unitsOfWork.For(typeof(MensagemOrfa)));
            Assert.Contains(typeof(MensagemOrfa).Namespace!, erro.Message);
        }

        [Fact]
        public void Mesmo_namespace_registrado_por_dois_contextos_falha_alto()
        {
            var services = new ServiceCollection();
            services.AddApplication();
            services.AddModuleRoute("A", NamespaceA);
            services.AddModuleRoute("B", NamespaceA);
            using var provider = services.BuildServiceProvider();

            Assert.Throws<InvalidOperationException>(() => provider.GetRequiredService<ModuleRouter>());
        }

        [Fact]
        public void Contexto_sem_a_porta_registrada_falha_alto_em_vez_de_usar_a_de_outro_contexto()
        {
            using var provider = Container();
            using var scope = provider.CreateScope();
            var stores = scope.ServiceProvider.GetRequiredService<IModuleService<IIdempotencyStore>>();

            var erro = Assert.Throws<InvalidOperationException>(() => stores.For(typeof(MensagemA)));
            Assert.Contains("'A'", erro.Message);
        }
    }
}
