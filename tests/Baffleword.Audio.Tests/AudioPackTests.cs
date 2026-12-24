// <copyright file="AudioPackTests.cs" company="Randy Northrup">
// Copyright (c) 2025 Randy Northrup. Licensed under the MIT License.
// </copyright>

namespace Baffleword.Audio.Tests;

using System.Text;
using AwesomeAssertions;
using Xunit;

public sealed class AudioPackTests
{
    [Fact]
    public void Open_GivesEachFilesOwnBytes()
    {
        AudioPack pack = AudioPack.Read(new MemoryStream(Pack(("Sounds/b.ogg", [4, 5]), ("Sounds/a.ogg", [1, 2, 3]))));

        pack.Files.Should().Equal("Sounds/a.ogg", "Sounds/b.ogg");
        Bytes(pack, "Sounds/a.ogg").Should().Equal(1, 2, 3);
        Bytes(pack, "Sounds/b.ogg").Should().Equal(4, 5);
        pack.Open("Sounds/c.ogg").Should().BeNull();
    }

    [Fact]
    public void Read_RefusesEveryTruncation()
    {
        byte[] whole = Pack(("Sounds/a.ogg", [1, 2, 3]), ("Sounds/b.ogg", [4, 5]));

        for (int length = 0; length < whole.Length; length++)
        {
            Action read = () => AudioPack.Read(new MemoryStream(whole, 0, length));
            read.Should().Throw<InvalidDataException>($"only {length} of {whole.Length} bytes are there");
        }
    }

    [Fact]
    public void Read_RefusesDamage()
    {
        byte[] extra = [.. Pack(("Sounds/a.ogg", [1])), 9];
        byte[] signature = Pack(("Sounds/a.ogg", [1]));
        signature[0] = (byte)'X';
        byte[] negative = Pack(("Sounds/a.ogg", [1]));
        negative.AsSpan(4, 4).Fill(0xFF);

        foreach (byte[] damaged in new[] { extra, signature, negative, Pack(("Sounds/a.ogg", [1]), ("Sounds/a.ogg", [2])) })
        {
            Action read = () => AudioPack.Read(new MemoryStream(damaged));
            read.Should().Throw<InvalidDataException>();
        }
    }

    private static byte[] Bytes(AudioPack pack, string file)
    {
        using Stream stream = pack.Open(file)!;
        using var copy = new MemoryStream();
        stream.CopyTo(copy);
        return copy.ToArray();
    }

    private static byte[] Pack(params (string Name, byte[] Data)[] files)
    {
        using var stream = new MemoryStream();
        using var writer = new BinaryWriter(stream);
        writer.Write("BWAP"u8);
        writer.Write(files.Length);
        foreach ((string name, byte[] data) in files)
        {
            byte[] encoded = Encoding.UTF8.GetBytes(name);
            writer.Write(encoded.Length);
            writer.Write(encoded);
            writer.Write(data.Length);
        }

        foreach ((_, byte[] data) in files)
        {
            writer.Write(data);
        }

        writer.Flush();
        return stream.ToArray();
    }
}
