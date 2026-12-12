using System;
using System.Buffers.Text;
using System.Runtime.InteropServices;
using System.Text;
using BwrApi.Native;

namespace Malco.Scene
{
    internal sealed class ShapeList
    {
        private BwrShape[] _shapes = new BwrShape[256];
        private byte[] _text = new byte[4096];
        private int _count;
        private int _textLength;
        private int _textStart = -1;

        public int Count => _count;
        public ReadOnlySpan<BwrShape> Shapes => new ReadOnlySpan<BwrShape>(_shapes, 0, _count);
        public ReadOnlySpan<byte> Text => new ReadOnlySpan<byte>(_text, 0, _textLength);

        public void Clear()
        {
            _count = 0;
            _textLength = 0;
            _textStart = -1;
        }

        public ref BwrShape Add()
        {
            if (_count == _shapes.Length) Array.Resize(ref _shapes, _shapes.Length * 2);
            ref BwrShape shape = ref _shapes[_count++];
            shape = default;
            return ref shape;
        }

        public ref BwrShape this[int index] => ref _shapes[index];

        public void BeginText() => _textStart = _textLength;

        public uint AddName(string value, out uint length)
        {
            var offset = _textLength;
            Write(value);
            length = (uint)(_textLength - offset);
            return (uint)offset;
        }

        public ShapeList Write(string value)
        {
            if (string.IsNullOrEmpty(value)) return this;
            Reserve(Encoding.UTF8.GetMaxByteCount(value.Length));
            _textLength += Encoding.UTF8.GetBytes(value, new Span<byte>(_text, _textLength, _text.Length - _textLength));
            return this;
        }

        public ShapeList Write(int value)
        {
            Reserve(11);
            Utf8Formatter.TryFormat(value, new Span<byte>(_text, _textLength, _text.Length - _textLength), out int written);
            _textLength += written;
            return this;
        }

        public ShapeList WriteClock(double seconds)
        {
            var whole = (int)Math.Ceiling(Math.Max(0d, seconds));
            Write(whole / 60);
            Write(whole % 60 < 10 ? ":0" : ":");
            return Write(whole % 60);
        }

        public ReadOnlySpan<byte> PendingText => _textStart < 0
            ? ReadOnlySpan<byte>.Empty
            : new ReadOnlySpan<byte>(_text, _textStart, _textLength - _textStart);

        public void DiscardText()
        {
            if (_textStart >= 0) _textLength = _textStart;
            _textStart = -1;
        }

        public void EndText(ref BwrShape shape)
        {
            shape.DataOffset = (uint)_textStart;
            shape.DataLen = (uint)(_textLength - _textStart);
            _textStart = -1;
        }

        public bool SameAs(ShapeList other)
        {
            return other != null && other._count == _count && other._textLength == _textLength &&
                   MemoryMarshal.AsBytes(Shapes).SequenceEqual(MemoryMarshal.AsBytes(other.Shapes)) &&
                   Text.SequenceEqual(other.Text);
        }

        private void Reserve(int bytes)
        {
            if (_textLength + bytes <= _text.Length) return;
            Array.Resize(ref _text, Math.Max(_text.Length * 2, _textLength + bytes));
        }
    }
}
