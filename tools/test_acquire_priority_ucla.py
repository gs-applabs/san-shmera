import copy
import unittest
from acquire_priority_ucla import confirm, MANIFEST
SERVICE="https://iiif.library.ucla.edu/iiif/2/ark%3A%2F21198%2Fzz0002pwnh"
def fixture():
    return {"@id":MANIFEST,"license":"https://creativecommons.org/licenses/by/4.0/",
            "label":"Hiroo Onoda with Gilbert Lindsay, 1975",
            "metadata":[{"label":"Creator","value":"Christine Maple, Los Angeles Times"}],
            "sequences":[{"canvases":[{"images":[{"resource":{"service":{"@id":SERVICE}}}]}]}]}
class Tests(unittest.TestCase):
    def test_exact(self): self.assertEqual(confirm(fixture()),SERVICE+"/full/1200,/0/default.jpg")
    def test_license(self):
        m=fixture();m["license"]="https://creativecommons.org/licenses/by-nc/4.0/"
        with self.assertRaises(ValueError): confirm(m)
    def test_subject(self):
        m=fixture();m["label"]="Another person, 1975"
        with self.assertRaises(ValueError): confirm(m)
    def test_resource_restriction(self):
        m=fixture();m["sequences"][0]["canvases"][0]["images"][0]["resource"]["rights"]="restricted"
        with self.assertRaises(ValueError): confirm(m)
    def test_unrelated_host(self):
        m=fixture();m["sequences"][0]["canvases"][0]["images"][0]["resource"]["service"]["@id"]="https://example.org/iiif/2/ark:/21198/zz0002pwnh"
        with self.assertRaises(ValueError): confirm(m)
if __name__=="__main__": unittest.main()
