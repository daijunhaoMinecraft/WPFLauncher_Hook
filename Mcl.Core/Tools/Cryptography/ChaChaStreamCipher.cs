using System;
using System.Text;

namespace Mcl.Core.Tools;

/// <summary>
///     ChaCha stream cipher in the shape the launcher's native core uses it: a 32-byte key, the fixed
///     twelve-byte nonce <c>163 NetEase\n</c>, a block counter that starts at zero and the round count
///     chosen by the caller (8, 12 or 20). Encryption and decryption are the same key-stream XOR, so a
///     single instance must not be reused for both directions.
/// </summary>
public sealed class ChaChaStreamCipher
{
    public const int KeySize = 32;
    public const int NonceSize = 12;
    public const int BlockSize = 64;

    /// <summary>Nonce the native core installs into every context instead of taking it from the caller.</summary>
    public const string HostNonceText = "163 NetEase\n";

    private static readonly uint[] Sigma = { 0x61707865, 0x3320646E, 0x79622D32, 0x6B206574 };

    private readonly byte[] _keyStream = new byte[BlockSize];
    private readonly uint[] _state = new uint[16];
    private readonly uint[] _working = new uint[16];
    private readonly int _doubleRounds;

    private int _keyStreamOffset = BlockSize;

    public ChaChaStreamCipher(uint rounds, byte[] key)
        : this(rounds, key, null)
    {
    }

    /// <param name="rounds">Total rounds, as the host passes them to its native context (8, 12 or 20).</param>
    /// <param name="key">Exactly <see cref="KeySize" /> bytes; the native core copies two whole vectors.</param>
    /// <param name="nonce">Twelve bytes; <c>null</c> selects the host nonce.</param>
    public ChaChaStreamCipher(uint rounds, byte[] key, byte[] nonce)
    {
        if (rounds < 2 || rounds > 40 || (rounds & 1) != 0)
            throw new ArgumentOutOfRangeException(nameof(rounds), rounds,
                "The ChaCha round count must be an even number from 2 to 40.");
        if (key == null) throw new ArgumentNullException(nameof(key));
        if (key.Length != KeySize)
            throw new ArgumentException($"The ChaCha key must be {KeySize} bytes.", nameof(key));
        if (nonce == null) nonce = Encoding.ASCII.GetBytes(HostNonceText);
        if (nonce.Length != NonceSize)
            throw new ArgumentException($"The ChaCha nonce must be {NonceSize} bytes.", nameof(nonce));

        _doubleRounds = (int)(rounds >> 1);
        Array.Copy(Sigma, _state, Sigma.Length);
        for (var index = 0; index < 8; index++)
            _state[4 + index] = ReadUInt32(key, index * 4);
        _state[12] = 0;
        for (var index = 0; index < 3; index++)
            _state[13 + index] = ReadUInt32(nonce, index * 4);
    }

    /// <summary>Current block counter, i.e. the number of key-stream blocks already produced.</summary>
    public uint BlockCounter => _state[12];

    /// <summary>Bytes already consumed from the buffered key-stream block; diagnostics only.</summary>
    public int KeyStreamOffset => _keyStreamOffset;

    /// <summary>XORs the next key-stream bytes over <paramref name="data" /> and returns the same array.</summary>
    public byte[] Process(byte[] data)
    {
        if (data == null) throw new ArgumentNullException(nameof(data));
        XorKeyStream(data, 0, data.Length);
        return data;
    }

    public void XorKeyStream(byte[] buffer, int offset, int count)
    {
        if (buffer == null) throw new ArgumentNullException(nameof(buffer));
        if (offset < 0) throw new ArgumentOutOfRangeException(nameof(offset), offset, "The offset must not be negative.");
        if (count < 0) throw new ArgumentOutOfRangeException(nameof(count), count, "The count must not be negative.");
        if (offset + count > buffer.Length)
            throw new ArgumentException("The requested range exceeds the buffer.", nameof(count));

        for (var index = 0; index < count; index++)
        {
            if (_keyStreamOffset == BlockSize)
            {
                GenerateKeyStreamBlock();
                _keyStreamOffset = 0;
            }

            buffer[offset + index] ^= _keyStream[_keyStreamOffset++];
        }
    }

    private void GenerateKeyStreamBlock()
    {
        Array.Copy(_state, _working, _state.Length);
        for (var round = 0; round < _doubleRounds; round++)
        {
            QuarterRound(0, 4, 8, 12);
            QuarterRound(1, 5, 9, 13);
            QuarterRound(2, 6, 10, 14);
            QuarterRound(3, 7, 11, 15);
            QuarterRound(0, 5, 10, 15);
            QuarterRound(1, 6, 11, 12);
            QuarterRound(2, 7, 8, 13);
            QuarterRound(3, 4, 9, 14);
        }

        unchecked
        {
            for (var index = 0; index < 16; index++)
            {
                var value = _working[index] + _state[index];
                var target = index * 4;
                _keyStream[target] = (byte)value;
                _keyStream[target + 1] = (byte)(value >> 8);
                _keyStream[target + 2] = (byte)(value >> 16);
                _keyStream[target + 3] = (byte)(value >> 24);
            }

            // The host increments the 32-bit word the twelve-byte nonce leaves free.
            _state[12]++;
        }
    }

    private void QuarterRound(int a, int b, int c, int d)
    {
        unchecked
        {
            _working[a] += _working[b];
            _working[d] = RotateLeft(_working[d] ^ _working[a], 16);
            _working[c] += _working[d];
            _working[b] = RotateLeft(_working[b] ^ _working[c], 12);
            _working[a] += _working[b];
            _working[d] = RotateLeft(_working[d] ^ _working[a], 8);
            _working[c] += _working[d];
            _working[b] = RotateLeft(_working[b] ^ _working[c], 7);
        }
    }

    private static uint RotateLeft(uint value, int amount) => (value << amount) | (value >> (32 - amount));

    private static uint ReadUInt32(byte[] data, int offset) =>
        (uint)(data[offset] | (data[offset + 1] << 8) | (data[offset + 2] << 16) | (data[offset + 3] << 24));
}
