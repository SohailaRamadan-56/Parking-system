using System.Net.Sockets;
using System.Text;

namespace Parking_System.Network;

public static class Framing
{
    private const int MaxMessageBytes = 64 * 1024;

    public static async Task WriteMessageAsync(NetworkStream stream, string message, CancellationToken ct)
    {
        byte[] payload = Encoding.UTF8.GetBytes(message);
        byte[] frame = new byte[4 + payload.Length];

        frame[0] = (byte)(payload.Length >> 24);
        frame[1] = (byte)(payload.Length >> 16);
        frame[2] = (byte)(payload.Length >> 8);
        frame[3] = (byte)payload.Length;
        Buffer.BlockCopy(payload, 0, frame, 4, payload.Length);

        await stream.WriteAsync(frame, 0, frame.Length, ct).ConfigureAwait(false);
        await stream.FlushAsync(ct).ConfigureAwait(false);
    }

    public static async Task<string?> ReadMessageAsync(NetworkStream stream, CancellationToken ct)
    {
        byte[]? header = await ReadExactAsync(stream, 4, ct).ConfigureAwait(false);
        if (header == null) return null;

        int length = (header[0] << 24) | (header[1] << 16) | (header[2] << 8) | header[3];
        if (length < 0 || length > MaxMessageBytes)
            throw new IOException("Invalid message length: " + length);

        byte[]? payload = await ReadExactAsync(stream, length, ct).ConfigureAwait(false);
        if (payload == null) return null;

        return Encoding.UTF8.GetString(payload);
    }

    private static async Task<byte[]?> ReadExactAsync(NetworkStream stream, int count, CancellationToken ct)
    {
        byte[] buffer = new byte[count];
        int offset = 0;

        while (offset < count)
        {
            int read = await stream.ReadAsync(buffer, offset, count - offset, ct).ConfigureAwait(false);
            if (read == 0) return null;
            offset += read;
        }

        return buffer;
    }
}