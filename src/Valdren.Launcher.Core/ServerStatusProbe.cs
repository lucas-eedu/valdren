using System.Net.Sockets;
using Valdren.Shared.Messages;

namespace Valdren.Launcher.Core;

/// <summary>Resultado da consulta de status do servidor.</summary>
/// <param name="Online">O servidor respondeu à consulta.</param>
/// <param name="ProtocolVersion">Versão do protocolo do servidor; nula se offline.</param>
/// <param name="Reason">Motivo de estar offline; nulo se online.</param>
public sealed record ServerStatus(bool Online, int? ProtocolVersion, string? Reason)
{
    /// <summary>Servidor no ar com a versão dada.</summary>
    public static ServerStatus Up(int protocolVersion) => new(true, protocolVersion, null);

    /// <summary>Servidor fora do ar, pelo motivo dado.</summary>
    public static ServerStatus Down(string reason) => new(false, null, reason);
}

/// <summary>
/// Consulta leve do status do servidor: abre TCP, manda só um
/// <see cref="StatusRequest"/> e espera o <see cref="ServerStatusReply"/>,
/// sem login. Os quadros são os da <c>Valdren.Shared</c>
/// (<see cref="MessageCodec"/> e <see cref="FrameReader"/>).
/// </summary>
public static class ServerStatusProbe
{
    /// <summary>
    /// Consulta o servidor. Nunca lança por falha de rede: devolve offline com
    /// o motivo (sem conexão, sem resposta no tempo limite, resposta inválida).
    /// </summary>
    public static async Task<ServerStatus> ProbeAsync(
        string host,
        int port,
        TimeSpan timeout,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(host);
        ArgumentOutOfRangeException.ThrowIfLessThan(port, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(port, 65535);
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(timeout, TimeSpan.Zero);

        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        deadline.CancelAfter(timeout);
        var token = deadline.Token;

        try
        {
            using var client = new TcpClient { NoDelay = true };
            await client.ConnectAsync(host, port, token).ConfigureAwait(false);
            var stream = client.GetStream();

            await stream.WriteAsync(MessageCodec.Encode(new StatusRequest()), token).ConfigureAwait(false);

            var reader = new FrameReader(256);
            var chunk = new byte[256];
            while (true)
            {
                if (reader.TryRead(out var message))
                {
                    return message is ServerStatusReply reply
                        ? ServerStatus.Up(reply.ProtocolVersion)
                        : ServerStatus.Down("resposta inesperada do servidor");
                }

                var read = await stream.ReadAsync(chunk, token).ConfigureAwait(false);
                if (read == 0)
                {
                    return ServerStatus.Down("conexão fechada sem resposta");
                }

                reader.Append(chunk.AsSpan(0, read));
            }
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return ServerStatus.Down($"sem resposta em {timeout.TotalSeconds:0.#} s");
        }
        catch (SocketException)
        {
            return ServerStatus.Down("não foi possível conectar");
        }
        catch (IOException)
        {
            return ServerStatus.Down("conexão interrompida");
        }
        catch (InvalidDataException)
        {
            return ServerStatus.Down("resposta inválida do servidor");
        }
    }
}
