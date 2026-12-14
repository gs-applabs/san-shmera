using System.Drawing;
using System.Drawing.Drawing2D;
using Chronikologio.UI;
using System.Text.Json;

if(args.Length!=1)throw new ArgumentException("Expected original flag directory.");
var result=new List<object>();
foreach(var region in new[]{"gr","cy"})
{
    using var stream=File.OpenRead(Path.Combine(args[0],region+".png"));
    using var png=new Bitmap(stream);
    using var original=new Bitmap(png); // exact legacy decode path
    foreach(var size in new[]{(30,20),(90,60),(1280,854)})
    {
        using var expected=new Bitmap(size.Item1,size.Item2);
        using(var g=Graphics.FromImage(expected))
        {
            g.InterpolationMode=InterpolationMode.HighQualityBicubic;
            g.PixelOffsetMode=PixelOffsetMode.HighQuality;
            g.SmoothingMode=SmoothingMode.AntiAlias;
            g.DrawImage(original,new Rectangle(0,0,size.Item1,size.Item2),0,0,original.Width,original.Height,GraphicsUnit.Pixel);
            using var border=new Pen(Color.FromArgb(90,128,128,128));
            g.DrawRectangle(border,0,0,size.Item1-1,size.Item2-1);
        }
        using var actual=Flags.Create(region,size.Item1,size.Item2);
        int differences=0;
        for(int y=0;y<actual.Height;y++)
        for(int x=0;x<actual.Width;x++)
        {
            var a=actual.GetPixel(x,y);var b=expected.GetPixel(x,y);
            if(a.ToArgb()!=b.ToArgb()&&!(a.A==0&&b.A==0))differences++;
        }
        result.Add(new{region,width=size.Item1,height=size.Item2,differentRenderedPixels=differences});
        if(differences!=0)
        {
            Console.WriteLine(JsonSerializer.Serialize(result));
            throw new InvalidDataException($"Legacy rendering differs: {region}, {differences} pixels.");
        }
    }
}
Console.WriteLine(JsonSerializer.Serialize(result,new JsonSerializerOptions{WriteIndented=true}));
