using System.Buffers.Binary;

namespace Chronikologio.Core;

/// <summary>Bounded reader of WGS84 PolyLine shapefile geometry only. No DBF,
/// external references or projection transformations. Caller verifies CRS and provenance.</summary>
public static class Coastline
{
    public readonly record struct Point(double Longitude,double Latitude);
    public const int MaxBytes=16*1024*1024,MaxPoints=500000;
    public static IReadOnlyList<Point[]> Read(string path)
    {
        using var s=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read);
        if(s.Length>MaxBytes)throw new InvalidDataException("Coastline too large.");
        var bytes=new byte[(int)s.Length];s.ReadExactly(bytes);
        if(s.ReadByte()!=-1)throw new InvalidDataException("Coastline changed while reading.");
        return Parse(bytes);
    }
    public static IReadOnlyList<Point[]> Parse(byte[] b)
    {
        if(b.Length<100||b.Length>MaxBytes)throw new InvalidDataException("Invalid shapefile length.");
        int BE(int p)=>BinaryPrimitives.ReadInt32BigEndian(b.AsSpan(p,4));
        int LE(int p)=>BinaryPrimitives.ReadInt32LittleEndian(b.AsSpan(p,4));
        double D(int p)=>BitConverter.Int64BitsToDouble(BinaryPrimitives.ReadInt64LittleEndian(b.AsSpan(p,8)));
        if(BE(0)!=9994||BE(24)*2L!=b.Length||LE(28)!=1000||LE(32)!=3)throw new InvalidDataException("Expected 2D PolyLine shapefile.");
        var result=new List<Point[]>();int offset=100,total=0;
        while(offset<b.Length)
        {
            if(b.Length-offset<8)throw new InvalidDataException("Truncated record.");
            long len=BE(offset+4)*2L;offset+=8;
            if(len<4||len>b.Length-offset)throw new InvalidDataException("Invalid shape record length.");
            int end=offset+(int)len,type=LE(offset);
            if(type==0){if(len!=4)throw new InvalidDataException("Invalid null shape.");offset=end;continue;}
            if(type!=3||len<44)throw new InvalidDataException("Unsupported shape record.");
            int parts=LE(offset+36),points=LE(offset+40);
            if(parts<1||points<2||parts>points||points>MaxPoints-total||44L+4L*parts+16L*points!=len)throw new InvalidDataException("Invalid shape counts.");
            int first=offset+44,xy=first+4*parts;
            if(LE(first)!=0)throw new InvalidDataException("Invalid first part.");
            for(int i=0;i<parts;i++)
            {
                int a=LE(first+4*i),z=i+1<parts?LE(first+4*(i+1)):points;
                if(a<0||z>points||z-a<2)throw new InvalidDataException("Invalid part bounds.");
                var line=new Point[z-a];
                for(int j=a;j<z;j++)
                {
                    var x=D(xy+16*j);var y=D(xy+16*j+8);
                    if(!double.IsFinite(x)||!double.IsFinite(y)||Math.Abs(x)>180||Math.Abs(y)>90)throw new InvalidDataException("Coordinates are not WGS84 degrees.");
                    line[j-a]=new(x,y);
                }
                result.Add(line);
            }
            total+=points;offset=end;
        }
        return result.AsReadOnly();
    }
}
