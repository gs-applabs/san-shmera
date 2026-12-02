import json
import unittest
from commons_original_pilot import plan, project, original_url, report_url
from test_derivative_review_ledger import fixture

class PilotTests(unittest.TestCase):
    def setUp(self):
        q=fixture()
        t=q["tasks"][0];t.update(sourceTitle="File:A.jpg",originalSha1="a"*40,originalBytes=123,declaredLicense="Public domain")
        self.raw=json.dumps(q).encode()
        self.rows=[{"pageId":1,"title":"File:A.jpg","sha1":"a"*40,"bytes":123}]
        self.info={"sha1":"a"*40,"size":123,"mime":"image/jpeg","url":"https://upload.wikimedia.org/wikipedia/commons/a/ab/A.jpg",
            "extmetadata":{"LicenseShortName":{"value":"Public domain"}}}
    def response(self):return {"query":{"pages":[{"pageid":1,"title":"File:A.jpg","imageinfo":[self.info]}]}}
    def test_exact_plan_and_projection(self):
        self.assertEqual(self.rows,plan(self.raw,self.rows))
        self.assertEqual(self.info["url"],project(self.response(),self.rows)[0]["url"])
    def test_changed_source_pin(self):
        self.info["size"]=124
        with self.assertRaises(ValueError):project(self.response(),self.rows)
    def test_provider_error_stops(self):
        for result in ({"error":{"code":"maxlag"}},{"warnings":{"x":"ratelimited"}}):
            with self.assertRaises(ValueError):project(result,self.rows)
    def test_reject_other_hosts_and_thumbnails(self):
        for url in ("http://upload.wikimedia.org/wikipedia/commons/A.jpg","https://example.org/A.jpg","https://upload.wikimedia.org/wikipedia/commons/thumb/A.jpg"):
            with self.assertRaises(ValueError):original_url(url)
    def test_protocol_relative_official_origin(self):
        self.assertEqual(self.info["url"],original_url(self.info["url"][6:]))
    def test_reject_unsafe_direct_paths(self):
        for url in ("//example.org/wikipedia/commons/a/ab/A.jpg",
                    "https://upload.wikimedia.org/wikipedia/commons/a/bc/A.jpg",
                    "https://upload.wikimedia.org/wikipedia/commons/a/ab/%2e%2e",
                    "https://upload.wikimedia.org/wikipedia/commons/a/ab/A%2fB.jpg",
                    "https://upload.wikimedia.org/wikipedia/commons/a/ab/A.jpg?x=%0A",
                    "https://upload.wikimedia.org/wikipedia/commons/a/ab/A.jpg?x="+"a"*4097):
            with self.subTest(url=url),self.assertRaises(ValueError):original_url(url)
    def test_official_query_preserved_fragment_removed(self):
        base=self.info["url"]
        self.info["url"]=base+"?download=1&token=example%2Bvalue#fragment"
        self.assertEqual(base+"?download=1&token=example%2Bvalue",project(self.response(),self.rows)[0]["url"])
        self.assertEqual(base,report_url(self.info["url"]))
    def test_duplicate_and_changed_plan(self):
        for rows in (self.rows*2,[self.rows[0]|{"bytes":124}]):
            with self.assertRaises(ValueError):plan(self.raw,rows)
    def test_changed_license_stops(self):
        self.info["extmetadata"]["Restrictions"]={"value":"review"}
        with self.assertRaises(ValueError):project(self.response(),self.rows)
if __name__=="__main__":
    unittest.main()
