import io
import unittest
from PIL import Image
from stage_webp_migration import convert
class WebpMigrationTests(unittest.TestCase):
    def test_lossless_transparent_pixels(self):
        im=Image.new("RGBA",(2,1));im.putdata([(17,42,99,0),(50,70,90,128)])
        data=io.BytesIO();im.save(data,format="PNG")
        raw,dimensions,_=convert(data.getvalue())
        self.assertEqual((2,1),dimensions)
        with Image.open(io.BytesIO(raw)) as converted:
            self.assertEqual(list(im.getdata()),list(converted.convert("RGBA").getdata()))
    def test_explicit_srgb_png_is_supported_and_unknown_transfer_refused(self):
        import struct
        from PIL.PngImagePlugin import PngInfo
        im=Image.new("RGBA",(2,2),(50,100,150,255))
        meta=PngInfo();meta.add(b"sRGB",b"\x00");meta.add(b"gAMA",struct.pack(">I",45455))
        buf=io.BytesIO();im.save(buf,format="PNG",pnginfo=meta)
        raw,dimensions,_=convert(buf.getvalue())
        self.assertEqual((2,2),dimensions)
        meta=PngInfo();meta.add(b"gAMA",struct.pack(">I",100000))
        buf=io.BytesIO();im.save(buf,format="PNG",pnginfo=meta)
        with self.assertRaises(ValueError):convert(buf.getvalue())
    def test_reject_animated_and_wrong_format(self):
        a=Image.new("RGBA",(2,2),(255,0,0,255));b=Image.new("RGBA",(2,2),(0,255,0,255))
        stream=io.BytesIO();a.save(stream,format="PNG",save_all=True,append_images=[b],duration=100,loop=0)
        with self.assertRaises(ValueError):convert(stream.getvalue())
        stream=io.BytesIO();a.convert("RGB").save(stream,format="JPEG")
        with self.assertRaises(ValueError):convert(stream.getvalue())
if __name__=="__main__":unittest.main()
