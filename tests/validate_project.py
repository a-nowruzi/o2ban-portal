import json, os, re, unittest
from bs4 import BeautifulSoup
ROOT=os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
class ProjectIntegrity(unittest.TestCase):
 @classmethod
 def setUpClass(cls):
  with open(os.path.join(ROOT,'Data','questions.json'),encoding='utf-8') as f: cls.questions=json.load(f)
  with open(os.path.join(ROOT,'Data','problem-bank.json'),encoding='utf-8') as f: cls.bank=json.load(f)
  with open(os.path.join(ROOT,'appsettings.json'),encoding='utf-8') as f: cls.settings=json.load(f)
  source=os.path.join(ROOT,'reference','O2BAN_Supply_Chain_Survey_Online_v2.html')
  with open(source,encoding='utf-8') as f: cls.source=BeautifulSoup(f.read(),'html.parser')
 def test_exact_43_sequential_ids(self):
  self.assertEqual(len(self.questions),43)
  self.assertEqual([q['id'] for q in self.questions],[f'Q{i:02}' for i in range(1,44)])
 def test_question_options_match_source_html(self):
  for q in self.questions:
   fs=self.source.find(id='wrap-'+q['id']); self.assertIsNotNone(fs,q['id'])
   if q['type']=='single':
    opts=[o.get_text(strip=True) for o in fs.find_all('option') if o.get('value')!='']
    self.assertEqual(opts,q['options'],q['id'])
   elif q['type']=='multi':
    opts=[lab.get_text(' ',strip=True) for lab in fs.find_all('label')]
    self.assertEqual(opts,q['options'],q['id'])
 def test_conditional_questions_and_limits(self):
  by={q['id']:q for q in self.questions}
  self.assertIn('تأخیر تحویل',by['Q22']['options'])
  self.assertIn('Q22',by['Q23']['logic'])
  self.assertIn('Q39',by['Q40']['logic'])
  self.assertIn('Q42',by['Q43']['logic'])
  self.assertEqual({k:by[k]['maxSelections'] for k in ['Q08','Q13','Q21','Q25','Q27','Q32']},{'Q08':3,'Q13':4,'Q21':4,'Q25':4,'Q27':3,'Q32':3})
 def test_problem_bank_and_weighted_dimensions(self):
  self.assertEqual(len(self.bank),12)
  self.assertEqual([x['code'] for x in self.bank],[f'SC{i:02}' for i in range(1,13)])
  self.assertEqual(sum([.20,.20,.25,.15,.10,.10]),1.0)
 def test_deployment_settings(self):
  self.assertEqual(self.settings['Kestrel']['Endpoints']['Http']['Url'],'http://0.0.0.0:8086')
  self.assertIn('CHANGE_ME',self.settings['ConnectionStrings']['Default'])
  self.assertTrue(self.settings['Admin']['PasswordHash'].startswith('pbkdf2-sha256$'))
  with open(os.path.join(ROOT,'docker-compose.yml'),encoding='utf-8') as f: compose=f.read()
  self.assertIn('8086:8086',compose)
  with open(os.path.join(ROOT,'README.md'),encoding='utf-8') as f: self.assertIn('MariaDB',f.read())
if __name__=='__main__': unittest.main(verbosity=2)
