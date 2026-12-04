using Godot;

namespace Valdren.Client.Interface;

/// <summary>
/// Preferências da tela de entrada guardadas na pasta de usuário do Godot
/// (<see cref="FilePath"/>), fora do repositório: o usuário lembrado, a marca
/// "Lembrar usuário" e o servidor e a porta de Opções. A senha nunca passa por
/// aqui: nenhum membro, chave ou parâmetro a recebe. Arquivo ausente ou
/// inválido usa os padrões, sem exceção. Outras seções do arquivo (como a
/// <c>selecao</c>, do último personagem) são preservadas ao gravar.
/// PROVISÓRIO: caminho, seções, chaves e padrões (ver
/// <c>docs/design/2026-12-03-valores-provisorios-login-e-conta.md</c>).
/// </summary>
public sealed class LoginPreferences
{
    /// <summary>PROVISÓRIO: arquivo das preferências.</summary>
    public const string FilePath = "user://preferencias.cfg";

    /// <summary>PROVISÓRIO: servidor padrão (o mesmo do launcher).</summary>
    public const string DefaultHost = "127.0.0.1";

    /// <summary>PROVISÓRIO: porta padrão (a mesma do launcher).</summary>
    public const int DefaultPort = 7700;

    private const string LoginSection = "login";
    private const string UsernameKey = "usuario";
    private const string RememberKey = "lembrar";
    private const string ServerSection = "servidor";
    private const string HostKey = "endereco";
    private const string PortKey = "porta";

    /// <summary>Usuário lembrado; vazio quando não há.</summary>
    public string RememberedUsername { get; private set; } = string.Empty;

    /// <summary>Marca "Lembrar usuário".</summary>
    public bool Remember { get; private set; }

    /// <summary>Endereço do servidor de Opções.</summary>
    public string Host { get; private set; } = DefaultHost;

    /// <summary>Porta do servidor de Opções.</summary>
    public int Port { get; private set; } = DefaultPort;

    /// <summary>Lê o arquivo; qualquer valor ausente ou inválido fica no padrão.</summary>
    public static LoginPreferences Load()
    {
        var preferences = new LoginPreferences();
        var file = new ConfigFile();
        if (file.Load(FilePath) != Error.Ok)
        {
            return preferences;
        }

        var username = ReadString(file, LoginSection, UsernameKey, string.Empty);
        var remember = ReadBool(file, LoginSection, RememberKey);
        preferences.Remember = remember;
        preferences.RememberedUsername = remember ? username : string.Empty;

        var host = ReadString(file, ServerSection, HostKey, DefaultHost).Trim();
        preferences.Host = host.Length > 0 ? host : DefaultHost;

        var port = ReadInt(file, ServerSection, PortKey, DefaultPort);
        preferences.Port = port is >= 1 and <= 65535 ? port : DefaultPort;
        return preferences;
    }

    /// <summary>
    /// Depois de um login aceito: marcado, guarda o usuário; desmarcado, apaga
    /// o usuário guardado.
    /// </summary>
    public void SetRememberedUsername(bool remember, string username)
    {
        Remember = remember;
        RememberedUsername = remember ? username : string.Empty;
        Save();
    }

    /// <summary>Guarda o servidor e a porta de Opções (já validados).</summary>
    public void SetServer(string host, int port)
    {
        Host = host;
        Port = port;
        Save();
    }

    /// <summary>
    /// Lê o arquivo e sobrescreve só as chaves das seções <c>login</c> e
    /// <c>servidor</c>: as outras seções (como a <c>selecao</c> de
    /// <see cref="SelectionPreferences"/>) são preservadas. Falha de leitura
    /// começa de um arquivo vazio.
    /// </summary>
    private void Save()
    {
        var file = new ConfigFile();
        if (file.Load(FilePath) != Error.Ok)
        {
            file = new ConfigFile();
        }

        file.SetValue(LoginSection, UsernameKey, RememberedUsername);
        file.SetValue(LoginSection, RememberKey, Remember);
        file.SetValue(ServerSection, HostKey, Host);
        file.SetValue(ServerSection, PortKey, Port);
        var error = file.Save(FilePath);
        if (error != Error.Ok)
        {
            GD.Print($"Não foi possível gravar as preferências: {error}");
        }
    }

    private static string ReadString(ConfigFile file, string section, string key, string fallback)
    {
        var value = file.GetValue(section, key, fallback);
        return value.VariantType == Variant.Type.String ? value.AsString() : fallback;
    }

    private static bool ReadBool(ConfigFile file, string section, string key)
    {
        var value = file.GetValue(section, key, false);
        return value.VariantType == Variant.Type.Bool && value.AsBool();
    }

    private static int ReadInt(ConfigFile file, string section, string key, int fallback)
    {
        var value = file.GetValue(section, key, fallback);
        return value.VariantType == Variant.Type.Int ? value.AsInt32() : fallback;
    }
}
