import io
import unittest
import zipfile
from retain_giga2_evidence import compare_places, member, review_commons, local_identity, verify_retained

class EvidenceTests(unittest.TestCase):
    def test_real_retained_snapshot_and_modified_manifest(self):
        import shutil, tempfile, json
        from pathlib import Path
        root=Path(__file__).resolve().parents[1]/"source-evidence/giga2-46505903627"
        self.assertFalse(verify_retained(root)["publicReleaseApproved"])
        with tempfile.TemporaryDirectory() as temp:
            copy=Path(temp)/"copy";shutil.copytree(root,copy)
            manifest=copy/"manifest.json";data=json.loads(manifest.read_text())
            data["publicReleaseApproved"]=True;manifest.write_text(json.dumps(data))
            with self.assertRaises(ValueError):verify_retained(copy)
    def test_compare_by_id_not_line_order(self):
        old=b"id,title,provenance,uri\n1,A,p,u\n2,B,p,u\n3,C,p,u\n"
        new=b"id,title,provenance,uri\n2,B,p,u\n1,A,changed,u\n4,D,p,u\n"
        delta=compare_places(old,new)
        self.assertEqual(["4"],delta["addedIds"])
        self.assertEqual(["3"],delta["removedIds"])
        self.assertEqual(["1"],delta["changedIds"])
        self.assertEqual(1,delta["unchangedCount"])
        with self.assertRaises(ValueError):compare_places(old,new+b"1,A,p,u\n")
    def test_archive_members_are_not_extracted_and_duplicates_rejected(self):
        stream=io.BytesIO()
        with zipfile.ZipFile(stream,"w") as archive:
            archive.writestr("source-staging/wikidata-review/candidates.json","[]")
        with zipfile.ZipFile(stream) as archive:
            self.assertEqual(b"[]",member(archive,"wikidata-review/candidates.json"))
        with zipfile.ZipFile(stream,"a") as archive:
            archive.writestr("other/wikidata-review/candidates.json","bad")
        with zipfile.ZipFile(stream) as archive:
            with self.assertRaises(ValueError):member(archive,"wikidata-review/candidates.json")
    def test_local_identity_distinguishes_derivatives_and_paths(self):
        import hashlib, tempfile
        from pathlib import Path
        with tempfile.TemporaryDirectory() as root:
            data=b"fixture"
            (Path(root)/"image.webp").write_bytes(data)
            expected=hashlib.sha1(data).hexdigest()
            self.assertEqual("exact-original-bytes",local_identity(root,"image.webp",expected,len(data))["status"])
            self.assertEqual("different-bytes-review-derivative",local_identity(root,"image.webp",expected,999)["status"])
            self.assertEqual("unsafe-path",local_identity(root,"../image.webp",expected,len(data))["status"])
            self.assertEqual("missing",local_identity(root,"missing.webp",expected,len(data))["status"])
    def test_commons_never_auto_approves_and_filters_description(self):
        import json
        pages={str(i):{"pageid":i,"title":f"File:Fixture {i}","imageinfo":[{"sha1":str(i),"size":1,
            "extmetadata":{"ImageDescription":{"value":"Do not retain"},"LicenseShortName":{"value":"CC BY 4.0"},"LicenseUrl":{"value":"<html>bad</html>"}}}]} for i in range(18)}
        projected=[{"pageId":i,"status":"evidence-only","localAssetMatchVerified":False,"publicReleaseApproved":False,
            "originalSha1":str(i),"canonicalTitle":f"File:Fixture {i}","sourceRefs":[{"files":["fixture.webp"]}]} for i in range(18)]
        raw=json.dumps({"query":{"pages":pages}}).encode()
        rows=review_commons(raw,projected)
        self.assertEqual(18,len(rows))
        self.assertEqual({"LicenseShortName":"CC BY 4.0"},rows[0]["rights"])
        self.assertTrue(all(not r["publicReleaseApproved"] and not r["localAssetMatchVerified"] for r in rows))
        projected[0]["publicReleaseApproved"]=True
        with self.assertRaises(ValueError):review_commons(raw,projected)

if __name__=="__main__":unittest.main()
