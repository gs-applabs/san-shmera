import io
import unittest
from PIL import Image
from acquire_priority_official_archives import confirm_nixon, crop_tito, navy_media, NIXON_MEDIA
NR=b"<p>work product of government employees and therefore not subject to copyright restrictions</p>"
NI=('<a href="'+NIXON_MEDIA+'">Roll WHPO-7658</a> Photographer: Moore, Robert <p>WHPO-7658-28, President Nixon and President of the Socialist Federal Republic of Yugoslavia Josip Broz Tito smiling toward one another</p>').encode()
VR=b"<p>All information on this site is in the public domain and may be distributed or copied unless otherwise specified.</p>"
VI=b'<p>Admiral Karl Doenitz is sworn in as a witness</p><p>SC 252952</p><p>Copyright Owner: National Archives</p><a href="/content/dam/test.jpg">Med (JPEG, 1280x1280px)</a>'
class Tests(unittest.TestCase):
    def test_nixon(self): confirm_nixon(NR,NI)
    def test_frame(self):
        with self.assertRaises(ValueError): confirm_nixon(NR,NI.replace(b"7658-28",b"7658-29"))
    def test_policy(self):
        with self.assertRaises(ValueError): confirm_nixon(b"<p>restricted</p>",NI)
    def test_crop(self):
        b=io.BytesIO()
        Image.new("RGB",(725,1000)).save(b,"JPEG")
        rgb,box,dims=crop_tito(b.getvalue())
        self.assertEqual((rgb.size,box,dims),((126,86),[40,675,166,761],[725,1000]))
    def test_geometry(self):
        b=io.BytesIO()
        Image.new("RGB",(725,900)).save(b,"JPEG")
        with self.assertRaises(ValueError): crop_tito(b.getvalue())
    def test_navy(self): self.assertEqual(navy_media(VR,VI),"https://www.history.navy.mil/content/dam/test.jpg")
    def test_navy_rights(self):
        with self.assertRaises(ValueError): navy_media(VR,VI.replace(b"National Archives",b"Private owner"))
    def test_navy_host(self):
        with self.assertRaises(ValueError): navy_media(VR,VI.replace(b"/content/dam/test.jpg",b"https://example.org/test.jpg"))
if __name__=="__main__": unittest.main()
