using Mediator;
using Microsoft.Extensions.DependencyInjection;

// Handlers dependem de serviços Scoped (repositórios, ICurrentUser, IUnitOfWork keyed). O default do
// Mediator.SourceGenerator é Singleton, o que causaria captive dependency; o atributo de assembly é a
// fonte da verdade do lifetime (o código gerado valida em runtime contra ele).
[assembly: MediatorOptions(ServiceLifetime = ServiceLifetime.Scoped)]
