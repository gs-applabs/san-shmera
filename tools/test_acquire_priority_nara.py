import unittest
from acquire_priority_nara import confirm, MEDIA_URL

RIGHTS = b"<p>The selected photographs are in the public domain and have no Use Restrictions.</p><li>Nuremberg Trials: looking down on the defendants' dock. Ca. 1945-46. 238-NT-592. National Archives Identifier: <a>540127</a></li>"
ITEM = ('<a href="'+MEDIA_URL+'">Enlarge</a><p>Hermann Goering, Rudolf Hess, Joachim von Ribbentrop, and other defendants sit in the courtroom of the German war crimes trials in Nuremberg, 1945. (238-NT-592)</p>').encode()

class IdentityTests(unittest.TestCase):
    def test_exact(self): confirm(RIGHTS, ITEM)
    def test_wrong_item(self):
        with self.assertRaises(ValueError): confirm(RIGHTS.replace(b"540127", b"540128"), ITEM)
    def test_wrong_rights(self):
        with self.assertRaises(ValueError): confirm(RIGHTS.replace(b"public domain", b"copyrighted"), ITEM)
    def test_wrong_subject(self):
        with self.assertRaises(ValueError): confirm(RIGHTS, ITEM.replace(b"Ribbentrop", b"Other"))
    def test_wrong_image(self):
        with self.assertRaises(ValueError): confirm(RIGHTS, ITEM.replace(MEDIA_URL.encode(), b"https://example.org/a.jpg"))

if __name__ == "__main__": unittest.main()
