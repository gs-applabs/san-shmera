using System.Buffers.Binary;
using Chronikologio.Core;
using Xunit;
namespace Chronikologio.Core.Tests;
public sealed class CoastlineTests
{
    private static byte[] Fixture()
    {
        var b=new byte[188];
        void BE(int offset,int value)=>BinaryPrimitives.WriteInt32BigEndian(b.AsSpan(offset),value);
        void LE(int offset,int value)=>BinaryPrimitives.WriteInt32LittleEndian(b.AsSpan(offset),value);
        void D(int offset,double value)=>BinaryPrimitives.WriteInt64LittleEndian(b.AsSpan(offset),BitConverter.DoubleToInt64Bits(value));
        BE(0,9994);BE(24,b.Length/2);LE(28,1000);LE(32,3);BE(100,1);BE(104,40);
        LE(108,3);LE(144,1);LE(148,2);LE(152,0);D(156,23);D(164,37);D(172,24);D(180,38);
        return b;
    }
    [Fact] public void ReadsTwoPoints()
    {
        var line=Assert.Single(Coastline.Parse(Fixture()));Assert.Equal(new Coastline.Point(23,37),line[0]);Assert.Equal(2,line.Length);
    }
    [Fact] public void RejectsMalformedAndOutOfBounds()
    {
        var b=Fixture();BinaryPrimitives.WriteInt32LittleEndian(b.AsSpan(148),int.MaxValue);Assert.Throws<InvalidDataException>(()=>Coastline.Parse(b));
        b=Fixture();BinaryPrimitives.WriteInt64LittleEndian(b.AsSpan(156),BitConverter.DoubleToInt64Bits(181));Assert.Throws<InvalidDataException>(()=>Coastline.Parse(b));
    }
}
