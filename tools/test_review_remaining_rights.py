import unittest
from review_remaining_rights import select,normalized,MAX_TITLES
class RemainingRightsTests(unittest.TestCase):
    def test_select_excludes_both_retained_title_forms_and_tracks_other_sources(self):
        items=[{"sourceUrl":"https://commons.wikimedia.org/wiki/File:"+n,"files":["fixture.webp"]} for n in ["First_image.jpg","Second_image.jpg","Third_image.jpg"]]
        items.append({"sourceUrl":"https://example.invalid/other","files":["other.webp"]})
        selected,total,other=select({"sourceReviewQueue":items},[{"title":"File:First image.jpg"},{"canonicalTitle":"File:Second image.jpg"}])
        self.assertEqual(["File:Third image.jpg"],list(selected))
        self.assertEqual(1,total);self.assertEqual(1,len(other))
        self.assertEqual("manual-source-review-required",other[0]["status"])
    def test_normalization_and_global_cap(self):
        self.assertEqual("File:Example image.jpg",normalized("File:example_image.jpg"))
        rows=[{"sourceUrl":f"https://commons.wikimedia.org/wiki/File:Image{i}.jpg","files":[]} for i in range(500)]
        selected,total,_=select({"sourceReviewQueue":rows},[])
        self.assertEqual(500,total);self.assertEqual(MAX_TITLES,len(selected))
if __name__=="__main__":unittest.main()
