import unittest
from retain_giga2_expanded import field_delta
from retain_giga2_evidence import digest

class FieldDeltaTests(unittest.TestCase):
    def test_exact_field_hashes_and_no_text_duplication(self):
        old=b"id,title,description\n1,A,old\n2,B,same\n"
        new=b"id,title,description\n2,B,same\n1,A,new\n"
        self.assertEqual([{"id":"1","fields":[{"field":"description","oldSha256":digest(b"old"),"newSha256":digest(b"new")}]}],field_delta(old,new))
    def test_refuse_new_ids_and_changed_schema(self):
        old=b"id,title\n1,A\n"
        with self.assertRaises(ValueError):field_delta(old,b"id,title\n2,B\n")
        with self.assertRaises(ValueError):field_delta(old,b"id,name\n1,A\n")
        with self.assertRaises(ValueError):field_delta(old,b"id,title\n1,A\n1,A\n")

if __name__=="__main__":unittest.main()
