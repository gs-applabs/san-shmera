import json
import tempfile
import unittest
from pathlib import Path
from prepare_cultural_pack import prepare
from stage_public_sources import sha
from review_wikidata import IDS, project

class IsolatedReviewTests(unittest.TestCase):
    def test_partial_pack_excludes_stale_files_and_refuses_overwrite(self):
        with tempfile.TemporaryDirectory() as root:
            stage=Path(root)/"stage";stage.mkdir()
            out=Path(root)/"new-pack"
            (stage/"met.json").write_bytes(b"fixture")
            (stage/"places.csv").write_bytes(b"stale")
            (stage/"report.json").write_text(json.dumps({"checkedAt":"fixture","sources":{"EXT-05":{"status":"staged-unreviewed","sha256":sha(b"fixture"),"url":"https://example.invalid"},"EXT-01":{"status":"blocked"}}}))
            (stage/"validation.json").write_text(json.dumps({"EXT-05":True,"EXT-01":False}))
            result=prepare(stage,out)
            self.assertFalse(result["publicReleaseApproved"])
            self.assertEqual(["met.json"],[x["file"] for x in result["files"]])
            self.assertFalse((out/"places.csv").exists())
            with self.assertRaises(ValueError):prepare(stage,out)
            self.assertEqual(b"fixture",(out/"met.json").read_bytes())
            with self.assertRaises(ValueError):prepare(stage,Path("cultural-data"))
    def test_modified_bytes_never_publish_partial_pack(self):
        with tempfile.TemporaryDirectory() as root:
            stage=Path(root);out=stage/"new-pack"
            (stage/"met.json").write_bytes(b"modified")
            (stage/"report.json").write_text(json.dumps({"checkedAt":"fixture","sources":{"EXT-05":{"status":"staged-unreviewed","sha256":sha(b"original"),"url":"https://example.invalid"}}}))
            (stage/"validation.json").write_text('{"EXT-05":true}')
            with self.assertRaises(ValueError):prepare(stage,out)
            self.assertFalse(out.exists())
    def test_authority_projection_preserves_claims_and_rejects_identity_change(self):
        claim={"rank":"normal","mainsnak":{"property":"P31","datavalue":{"value":{"id":"Q5"}}}}
        date={"rank":"normal","mainsnak":{"property":"P569","datavalue":{"value":{"time":"-00000000384-00-00T00:00:00Z","precision":9,"calendarmodel":"fixture"}}},"references":[{"hash":"fixture"}],"qualifiers":{"P1480":[]}}
        entities={q:{"id":q,"type":"item","lastrevid":1,"labels":{"en":{"value":"Synthetic fixture"}},"claims":{"P31":[claim],"P569":[date]}} for q in IDS}
        raw=lambda:json.dumps({"entities":entities}).encode()
        rows=project(raw())
        self.assertEqual(len(IDS),len(rows))
        self.assertEqual([date],rows[0]["claims"]["P569"])
        entities[IDS[0]]["id"]="Q999"
        with self.assertRaises(ValueError):project(raw())
        with self.assertRaises(ValueError):project(b'{"entities":{},"entities":{}}')

if __name__=="__main__":unittest.main()
