import unittest
from pathlib import Path
from tempfile import TemporaryDirectory
from retain_giga2_evidence import local_identity
from build_derivative_review_queue import build_queue
class QueueTests(unittest.TestCase):
    def test_group_only_same_source_and_bytes(self):
        with TemporaryDirectory() as d:
            root=Path(d)
            for name in ("a.webp","b.webp","c.webp"):(root/name).write_bytes(b"identical")
            def row(page,files,license_,restriction=""):
                return {"pageId":page,"canonicalTitle":"File:Example.jpg","descriptionUrl":"https://commons.wikimedia.org/wiki/File:Example.jpg","originalSha1":"0"*40,"originalBytes":100,"metadata":{"LicenseShortName":license_,"Restrictions":restriction,"AttributionRequired":"false","Artist":"Example"},"localAssetMatchVerified":False,"publicReleaseApproved":False,"localByteChecks":[local_identity(root,n,"0"*40,100) for n in files]}
            rows=[row(1,["a.webp","b.webp"],"Public domain"),row(2,["c.webp"],"CC BY 4.0","review")]
            report=build_queue(rows,root)
            self.assertEqual(2,report["reviewTasks"])
            self.assertEqual(1,report["duplicateReferenceSavings"])
            self.assertEqual(1,len(report["crossSourceHashConflicts"]))
            self.assertEqual(0,report["tasks"][0]["priority"])
            self.assertFalse(report["publicReleaseApproved"])
            (root/"a.webp").write_bytes(b"changed")
            with self.assertRaises(ValueError):build_queue(rows,root)
if __name__=="__main__":unittest.main()
