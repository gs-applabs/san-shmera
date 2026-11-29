import unittest
from datetime import datetime, timezone
from source_access_policy import decide

class SourceAccessPolicyTests(unittest.TestCase):
    def test_requires_authorization(self):
        self.assertEqual(decide(200,0).action,"stop")
    def test_restrictions_stop_even_when_authorized(self):
        for status in (401,403,407,451):
            self.assertEqual(decide(status,0,authorized=True).action,"stop")
        self.assertEqual(decide(200,0,authorized=True,challenge=True).action,"stop")
    def test_retry_after_seconds_and_budget(self):
        self.assertEqual(decide(429,0,authorized=True,retry_after="120").seconds,120)
        self.assertEqual(decide(503,2,authorized=True).seconds,120)
        self.assertEqual(decide(429,3,authorized=True).action,"stop")
        self.assertEqual(decide(429,0,authorized=True,retry_after="7200").action,"stop")
    def test_retry_after_http_date(self):
        now=datetime(2026,11,28,12,0,tzinfo=timezone.utc)
        self.assertGreaterEqual(decide(503,0,authorized=True,retry_after="Sat, 28 Nov 2026 12:02:00 GMT",now=now).seconds,120)
        self.assertEqual(decide(429,0,authorized=True,retry_after="bad",now=now).action,"stop")
    def test_redirect_not_automatic(self):
        self.assertEqual(decide(302,0,authorized=True).action,"stop")
    def test_payload_and_cache(self):
        self.assertEqual(decide(200,0,authorized=True).action,"inspect")
        self.assertEqual(decide(304,0,authorized=True).action,"cache")

if __name__=="__main__":
    unittest.main()
