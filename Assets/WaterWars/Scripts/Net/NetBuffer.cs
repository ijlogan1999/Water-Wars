// NetBuffer.cs
// ---------------------------------------------------------------------------
// Online play sends small packets of bytes between computers. These two
// helpers pack numbers and text into bytes (NetWriter) and unpack them again
// on the other side (NetReader). Both sides must write and read things in
// exactly the same order.
// ---------------------------------------------------------------------------

using System;
using System.Text;
using UnityEngine;

namespace WaterWars
{
    /// The same 4 bytes seen as a decimal number or as a whole number.
    [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Explicit)]
    struct FloatBits
    {
        [System.Runtime.InteropServices.FieldOffset(0)] public float F;
        [System.Runtime.InteropServices.FieldOffset(0)] public int I;
    }

    public class NetWriter
    {
        public byte[] Data = new byte[2048];
        public int Length;

        public NetWriter Reset() { Length = 0; return this; }

        void Need(int more)
        {
            if (Length + more <= Data.Length) return;
            Array.Resize(ref Data, Mathf.Max(Data.Length * 2, Length + more));
        }

        public void Byte(int v) { Need(1); Data[Length++] = (byte)v; }
        public void Bool(bool v) { Byte(v ? 1 : 0); }
        public void SByte(int v) { Byte((byte)(sbyte)Mathf.Clamp(v, -128, 127)); }
        public void UShort(int v) { v = Mathf.Clamp(v, 0, 65535); Need(2); Data[Length++] = (byte)v; Data[Length++] = (byte)(v >> 8); }
        public void Short(int v) { v = Mathf.Clamp(v, -32768, 32767); Need(2); Data[Length++] = (byte)v; Data[Length++] = (byte)(v >> 8); }
        public void Int(int v) { Need(4); for (int i = 0; i < 4; i++) Data[Length++] = (byte)(v >> (8 * i)); }
        public void Long(long v) { Need(8); for (int i = 0; i < 8; i++) Data[Length++] = (byte)(v >> (8 * i)); }

        public void Float(float v)
        {
            // Send the float's exact bits as a whole number.
            var bits = new FloatBits { F = v };
            Int(bits.I);
        }

        public void Vec(Vector3 v) { Float(v.x); Float(v.y); Float(v.z); }

        /// An angle in degrees, squeezed into 2 bytes (plenty for aiming).
        public void Angle(float degrees) { Short(Mathf.RoundToInt(Mathf.DeltaAngle(0f, degrees) * 100f)); }

        /// A 0..max number squeezed into one byte.
        public void Unit(float v, float max) { Byte(Mathf.RoundToInt(Mathf.Clamp01(v / max) * 255f)); }

        public void Color(Color c)
        {
            Byte(Mathf.RoundToInt(Mathf.Clamp01(c.r) * 255f)); Byte(Mathf.RoundToInt(Mathf.Clamp01(c.g) * 255f));
            Byte(Mathf.RoundToInt(Mathf.Clamp01(c.b) * 255f)); Byte(Mathf.RoundToInt(Mathf.Clamp01(c.a) * 255f));
        }

        public void Rotation(Quaternion q) { Vector3 e = q.eulerAngles; Angle(e.x); Angle(e.y); Angle(e.z); }

        public void String(string s)
        {
            var bytes = Encoding.UTF8.GetBytes(s ?? "");
            int n = Mathf.Min(bytes.Length, 60000);
            UShort(n);
            Need(n);
            Buffer.BlockCopy(bytes, 0, Data, Length, n);
            Length += n;
        }

        public void Bytes(byte[] src, int count)
        {
            Need(count);
            Buffer.BlockCopy(src, 0, Data, Length, count);
            Length += count;
        }
    }

    public class NetReader
    {
        byte[] data;
        int pos, end;

        /// True if a packet was cut short or garbled. Whoever is reading should then throw the packet away.
        public bool Bad { get; private set; }
        public int Left { get { return end - pos; } }

        public NetReader Start(byte[] bytes, int length) { data = bytes; pos = 0; end = length; Bad = false; return this; }

        bool Has(int n)
        {
            if (pos + n <= end) return true;
            Bad = true;
            pos = end;
            return false;
        }

        public int Byte() { return Has(1) ? data[pos++] : 0; }
        public bool Bool() { return Byte() != 0; }
        public int SByte() { return (sbyte)Byte(); }
        public int UShort() { if (!Has(2)) return 0; int v = data[pos] | (data[pos + 1] << 8); pos += 2; return v; }
        public int Short() { return (short)UShort(); }
        public int Int() { if (!Has(4)) return 0; int v = data[pos] | (data[pos + 1] << 8) | (data[pos + 2] << 16) | (data[pos + 3] << 24); pos += 4; return v; }
        public long Long() { long lo = (uint)Int(); long hi = (uint)Int(); return lo | (hi << 32); }
        public float Float() { var bits = new FloatBits { I = Int() }; return bits.F; }
        public Vector3 Vec() { float x = Float(), y = Float(), z = Float(); return new Vector3(x, y, z); }
        public float Angle() { return Short() / 100f; }
        public float Unit(float max) { return Byte() / 255f * max; }
        public Color Color() { float r = Byte() / 255f, g = Byte() / 255f, b = Byte() / 255f, a = Byte() / 255f; return new Color(r, g, b, a); }
        public Quaternion Rotation() { float x = Angle(), y = Angle(), z = Angle(); return Quaternion.Euler(x, y, z); }

        public string String()
        {
            int n = UShort();
            if (!Has(n)) return "";
            string s = Encoding.UTF8.GetString(data, pos, n);
            pos += n;
            return s;
        }
    }
}
