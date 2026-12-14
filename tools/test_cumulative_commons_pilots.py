import unittest
from cumulative_commons_pilots import read_third
class CumulativeTests(unittest.TestCase):
    def test_bad_archive_rejected_before_parsing(self):
        for raw in (b"",b"not a zip",b"x"*(1024*1024+1)):
            with self.assertRaisesRegex(ValueError,"digest mismatch"):
                read_third(raw,b"",{},[])
if __name__=="__main__":unittest.main()
