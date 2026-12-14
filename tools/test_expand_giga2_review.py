import unittest
from unittest.mock import patch
import json
from expand_giga2_review import rights_queue, request, AUTHORITY_IDS, MAX_TITLES
from review_wikidata import project

class ExpandReviewTests(unittest.TestCase):
    def test_batch_is_bounded_and_excludes_retained_titles(self):
        rows=[{"sourceUrl":f"https://commons.wikimedia.org/wiki/File:Fixture_{i}.jpg","files":[str(i)]} for i in range(120)]
        rows.append({"sourceUrl":"https://example.invalid/wiki/File:Excluded.jpg","files":[]})
        selected,total=rights_queue({"sourceReviewQueue":rows},[{"title":"File:Fixture 0.jpg"}])
        self.assertEqual(119,total)
        self.assertEqual(MAX_TITLES,len(selected))
        self.assertNotIn("File:Fixture 0.jpg",selected)
    def test_api_error_even_with_http_success_stops(self):
        with patch("expand_giga2_review.download",return_value=b'{"error":{"code":"maxlag"}}'):
            with self.assertRaises(ValueError):request("https://example.invalid",1000)
    def test_authority_custom_batch_validates_id(self):
        self.assertEqual(20,len(set(AUTHORITY_IDS)))
        row={"id":"Q123","type":"item","lastrevid":1,"labels":{"en":{"value":"Fixture"}},"claims":{"P31":[{"rank":"normal","mainsnak":{"property":"P31","datavalue":{"value":{"id":"Q5"}}}}]}}
        raw=json.dumps({"entities":{"Q123":row}}).encode()
        self.assertEqual("Q123",project(raw,("Q123",))[0]["id"])
        with self.assertRaises(ValueError):project(raw,("Q124",))

if __name__=="__main__":unittest.main()
