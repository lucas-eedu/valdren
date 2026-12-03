using Valdren.Server.Characters;
using Valdren.Shared.Appearance;

namespace Valdren.Tests;

/// <summary>Atalhos de criação de personagem nos testes que não tratam da aparência.</summary>
public static class TestCharacters
{
    /// <summary>
    /// Cria o personagem com a aparência padrão (<see cref="CharacterLookDefaults.Look"/>),
    /// para os testes que não tratam da aparência.
    /// </summary>
    public static Task<CharacterOutcome> CreateAsync(
        this CharacterService service, long accountId, string? name, string? classId) =>
        service.CreateAsync(accountId, name, classId, CharacterLookDefaults.Look);
}
