import json
import unittest
from next_commons_pilot import select
from test_derivative_review_ledger import fixture

class NextPilotTests(unittest.TestCase):
    def raw(self):
        q=fixture();template=q["tasks"][0]
        q["tasks"]=[template|{"sourcePageId":n,"files":[f"{n}.webp"],"sourceTitle":f"File:{n}.jpg","originalSha1":"a"*40,"originalBytes":size,"declaredLicense":"Public domain","reasons":[]} for n,size in [(1,300),(2,100),(3,200),(4,50)]]
        q.update(reviewTasks=4,sourceGroups=4,localReferences=4)
        return q
    def select(self,q,done=()):
        return select(json.dumps(q).encode(),set(done))
    def test_order_and_exclusion(self):
        chosen,count=self.select(self.raw(),[4])
        self.assertEqual([2,3,1],[p["pageId"] for p in chosen]);self.assertEqual(count,3)
    def test_restricted_and_license(self):
        q=self.raw();q["tasks"][0]["reasons"]=["source-restrictions"];q["tasks"][1]["declaredLicense"]="CC BY 4.0"
        self.assertEqual([4,3],[p["pageId"] for p in self.select(q)[0]])
    def test_no_eligible(self):
        self.assertEqual(self.select(self.raw(),[1,2,3,4]),([],0))
    def test_conflicting_pin_excludes_whole_page(self):
        q=self.raw();t=q["tasks"][0]|{"files":["other.webp"],"localSha256":"b"*64,"originalBytes":301}
        q["tasks"].append(t);q.update(reviewTasks=5,localReferences=5)
        self.assertEqual([4,2,3],[p["pageId"] for p in self.select(q)[0]])

if __name__=="__main__":unittest.main()
