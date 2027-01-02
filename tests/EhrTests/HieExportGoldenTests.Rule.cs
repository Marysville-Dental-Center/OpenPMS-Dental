// What the summary of care says when the chart has no code, or a row that is gone (docs/specs/od-service-jobs-api.md, section 4, "What the summary of care says"): the patients
// 3 to 7 of tests\EhrTests\Golden\Generated-SummaryOfCare.seed.sql, each with its recorded document in tests\EhrTests\Golden\SummaryOfCare (Rule-*.xml, which the OpenPMS API's
// port of the generator compares its own with), the rules of the implementation guide that the documents keep, what the program's own import reads back from them, and the
// warnings that the windows show. The guide is C-CDA R1.1 (July 2012), whose template ids the documents declare. HL7 publishes no Schematron for it, so its SHALL rules are
// checked here, by their CONF numbers.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Xml;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;

namespace EhrTests {
	public partial class HieExportGoldenTests {
		private const long PAT_NUM_ALLERGIES=3;
		private const long PAT_NUM_PROBLEMS_MEDICATIONS=4;
		private const long PAT_NUM_PROBLEMS_OTHER_ORDER=5;
		private const long PAT_NUM_EMPTY=6;
		private const long PAT_NUM_OTHER_SECTIONS=7;
		private const string T="2.16.840.1.113883.10.20.22.";

		///<summary>For each template: what it SHALL have, as an XPath that finds it (from the element with the template), and the rule's number.</summary>
		private static readonly (string template,string xpath,string conf)[] _arrayRules={
			(T+"2.6.1","h:text","CONF:7530"),(T+"2.6.1","h:entry[h:act/h:templateId/@root='"+T+"4.30']","CONF:7531, 15446"),
			(T+"2.5.1","h:text","CONF:9182"),(T+"2.5.1","h:entry[h:act/h:templateId/@root='"+T+"4.3']","CONF:9183, 15506"),
			(T+"2.1.1","h:text","CONF:7571"),(T+"2.1.1","h:entry[h:substanceAdministration/h:templateId/@root='"+T+"4.16']","CONF:7572, 15500"),
			(T+"2.22.1","h:text","CONF:8708"),(T+"2.22.1","h:entry[h:encounter/h:templateId/@root='"+T+"4.49']","CONF:8709, 15468"),
			(T+"2.2.1","h:text","CONF:9018"),(T+"2.2.1","h:entry[h:substanceAdministration/h:templateId/@root='"+T+"4.52']","CONF:9019, 15495"),
			(T+"2.7.1","h:text","CONF:7894"),
			(T+"2.3.1","h:text","CONF:7111"),(T+"2.3.1","h:entry[h:organizer/h:templateId/@root='"+T+"4.1']","CONF:7112, 15516"),
			(T+"2.4.1","h:text","CONF:7275"),(T+"2.4.1","h:entry[h:organizer/h:templateId/@root='"+T+"4.26']","CONF:7276, 15964"),
			//Allergies
			(T+"4.30","h:id","CONF:7472"),(T+"4.30","h:code","CONF:7477"),(T+"4.30","h:statusCode[@code='active' or @code='completed']","CONF:7485, 19086"),(T+"4.30","h:effectiveTime","CONF:7498"),
			(T+"4.30","h:entryRelationship/h:observation[h:templateId/@root='"+T+"4.7']","CONF:7509, 14925"),
			(T+"4.7","h:id","CONF:7382"),(T+"4.7","h:code","CONF:15947"),(T+"4.7","h:statusCode","CONF:19084"),(T+"4.7","h:effectiveTime","CONF:7387"),(T+"4.7","h:value[@xsi:type='CD']/@code","CONF:7390, 9139"),
			(T+"4.28","h:statusCode","CONF:7321"),(T+"4.28","h:value[@xsi:type='CE']","CONF:7322"),
			(T+"4.9","parent::h:entryRelationship[@typeCode='MFST']","CONF:7907"),(T+"4.9","h:id","CONF:7329"),(T+"4.9","h:code","CONF:16851"),(T+"4.9","h:statusCode","CONF:7328"),(T+"4.9","h:value[@xsi:type='CD']","CONF:7335"),
			//Problems
			(T+"4.3","h:id","CONF:9026"),(T+"4.3","h:code","CONF:9027"),(T+"4.3","h:statusCode[@code='active' or @code='completed']","CONF:9029"),(T+"4.3","h:effectiveTime/h:low","CONF:9030, 9032"),
			(T+"4.3","h:entryRelationship/h:observation[h:templateId/@root='"+T+"4.4']","CONF:9034, 15980"),
			(T+"4.4","h:id","CONF:9043"),(T+"4.4","h:code","CONF:9045"),(T+"4.4","h:statusCode","CONF:9049"),(T+"4.4","h:value[@xsi:type='CD']","CONF:9058"),
			(T+"4.6","h:statusCode","CONF:7364"),(T+"4.6","h:value[@xsi:type='CD']/@code","CONF:7365"),
			(T+"4.68","h:id","CONF:14284"),(T+"4.68","h:code","CONF:14314"),(T+"4.68","h:statusCode","CONF:14286"),(T+"4.68","h:value[@xsi:type='CD']","CONF:14291"),
			(T+"4.73","h:id","CONF:14321"),(T+"4.73","h:code","CONF:14804"),(T+"4.73","h:statusCode","CONF:14323"),(T+"4.73","h:value[@xsi:type='CD']","CONF:14349"),
			(T+"4.67","h:id","CONF:13907"),(T+"4.67","h:code/@code","CONF:13908, 26448"),(T+"4.67","h:statusCode","CONF:13929"),(T+"4.67","h:effectiveTime","CONF:13930"),(T+"4.67","h:value","CONF:13932"),
			//Medications and vaccines
			(T+"4.16","h:id","CONF:7500"),(T+"4.16","h:statusCode","CONF:7507"),(T+"4.16","h:effectiveTime/h:low","CONF:7508, 7511"),(T+"4.16","h:effectiveTime/h:high","CONF:7508, 7512"),
			(T+"4.16","h:consumable/h:manufacturedProduct[h:templateId/@root='"+T+"4.23']","CONF:7520, 16085"),(T+"4.23","h:manufacturedMaterial/h:code","CONF:7411"),
			(T+"4.52","@negationInd","CONF:8985"),(T+"4.52","h:id","CONF:8829"),(T+"4.52","h:statusCode","CONF:8833"),(T+"4.52","h:effectiveTime","CONF:8834"),
			(T+"4.52","h:consumable/h:manufacturedProduct[h:templateId/@root='"+T+"4.54']","CONF:8847, 15546"),(T+"4.54","h:manufacturedMaterial/h:code","CONF:9006, 9007"),
			//Encounters, procedures and smoking
			(T+"4.49","h:id","CONF:8713"),(T+"4.49","h:effectiveTime","CONF:8715"),(T+"4.80","h:entryRelationship/h:observation[h:templateId/@root='"+T+"4.4']","CONF:14892, 14898"),
			(T+"4.14","h:id","CONF:7655"),(T+"4.14","h:code","CONF:7656"),(T+"4.14","h:statusCode","CONF:7661"),
			(T+"4.78","h:statusCode","CONF:14809"),(T+"4.78","h:effectiveTime/h:low","CONF:14814, 14818"),(T+"4.78","h:value[@xsi:type='CD']","CONF:14810"),
			//Results and vital signs
			(T+"4.1","h:id","CONF:7127"),(T+"4.1","h:code","CONF:7128"),(T+"4.1","h:statusCode/@code","CONF:7123, 14848"),(T+"4.1","h:component/h:observation[h:templateId/@root='"+T+"4.2']","CONF:7124, 14850"),
			(T+"4.2","h:id","CONF:7137"),(T+"4.2","h:code","CONF:7133"),(T+"4.2","h:statusCode/@code","CONF:7134, 14849"),(T+"4.2","h:effectiveTime","CONF:7140"),(T+"4.2","h:value","CONF:7143"),
			(T+"4.26","h:id","CONF:7282"),(T+"4.26","h:code","CONF:19176"),(T+"4.26","h:statusCode","CONF:7284"),(T+"4.26","h:effectiveTime","CONF:7288"),
			(T+"4.26","h:component/h:observation[h:templateId/@root='"+T+"4.27']","CONF:7285, 15946"),
			(T+"4.27","h:id","CONF:7300"),(T+"4.27","h:code","CONF:7301"),(T+"4.27","h:statusCode","CONF:7303"),(T+"4.27","h:effectiveTime","CONF:7304"),(T+"4.27","h:value[@xsi:type='PQ']","CONF:7305"),
		};

		private static string Generate(long patNum) {
			return EhrCCD.GenerateSummaryOfCare(Patients.GetPat(patNum),out string _,canValidate:false);
		}

		private static XmlDocument Load(string xml,out XmlNamespaceManager xmlNamespaceManager) {
			XmlDocument xmlDocument=new XmlDocument();
			xmlDocument.LoadXml(xml);
			xmlNamespaceManager=new XmlNamespaceManager(xmlDocument.NameTable);
			xmlNamespaceManager.AddNamespace("h","urn:hl7-org:v3");
			xmlNamespaceManager.AddNamespace("xsi","http://www.w3.org/2001/XMLSchema-instance");
			return xmlDocument;
		}

		private static List<XmlNode> Select(string xml,string xpath) {
			return Load(xml,out XmlNamespaceManager xmlNamespaceManager).SelectNodes(xpath,xmlNamespaceManager)!.Cast<XmlNode>().ToList();
		}

		///<summary>The attribute, "" without it.</summary>
		private static string Attribute(XmlNode xmlNode,string name) {
			return xmlNode.Attributes![name]?.Value??"";
		}

		///<summary>The rows of the readable table of the section with this template, the cells of each joined by " | ".</summary>
		private static List<string> GetRows(string xml,string template) {
			return Select(xml,"//h:section[h:templateId/@root='"+T+template+"']/h:text//h:tbody/h:tr").Select(x => string.Join(" | ",x.ChildNodes.Cast<XmlNode>().Select(y => y.InnerText))).ToList();
		}

		private static void AssertKeepsTheGuide(string xml,string document) {
			XmlDocument xmlDocument=Load(xml,out XmlNamespaceManager xmlNamespaceManager);
			List<string> listBroken=new List<string>();
			foreach((string template,string xpath,string conf) in _arrayRules) {
				foreach(XmlNode xmlNode in xmlDocument.SelectNodes("//*[h:templateId/@root='"+template+"']",xmlNamespaceManager)!) {
					if(xmlNode.SelectNodes(xpath,xmlNamespaceManager)!.Count==0) {
						listBroken.Add(document+": "+conf+", "+xmlNode.LocalName+" "+template+" has no "+xpath);
					}
				}
			}
			//An id without what it says is no id (the schema: a root is an OID or a GUID).
			foreach(XmlNode xmlNode in xmlDocument.SelectNodes("//h:id[(not(@root) and not(@nullFlavor)) or @root='' or @extension='']",xmlNamespaceManager)!) {
				listBroken.Add(document+": an empty id, "+xmlNode.ParentNode!.LocalName+" "+xmlNode.OuterXml);
			}
			Assert.AreEqual(0,listBroken.Count,string.Join("\r\n",listBroken.Distinct()));
		}

		///<summary>Each patient's document against its recorded file, byte for byte.  EHR_RECORD_GOLDEN=1 records them again.</summary>
		[TestMethod]
		[DataRow(PAT_NUM_ALLERGIES,"Rule-Allergies.xml")]
		[DataRow(PAT_NUM_PROBLEMS_MEDICATIONS,"Rule-ProblemsMedications.xml")]
		[DataRow(PAT_NUM_PROBLEMS_OTHER_ORDER,"Rule-ProblemsOtherOrder.xml")]
		[DataRow(PAT_NUM_EMPTY,"Rule-EmptyChart.xml")]
		[DataRow(PAT_NUM_OTHER_SECTIONS,"Rule-OtherSections.xml")]
		public void SummaryOfCare_Rule_XmlAsRecorded(long patNum,string golden) {
			string xml=CdaGeneratedCcdTests.GenerateStableXml(() => Generate(patNum));
			CdaGeneratedCcdTests.AssertXmlMatches(@"SummaryOfCare\"+golden,xml);
		}

		///<summary>The SHALL rules of the guide, for whole documents and for one whose sections were all left out.</summary>
		[TestMethod]
		public void SummaryOfCare_KeepsTheRulesOfTheGuide() {
			foreach(long patNum in new[] { PAT_NUM,PAT_NUM_ALLERGIES,PAT_NUM_PROBLEMS_MEDICATIONS,PAT_NUM_PROBLEMS_OTHER_ORDER,PAT_NUM_EMPTY,PAT_NUM_OTHER_SECTIONS }) {
				AssertKeepsTheGuide(Generate(patNum),"PatNum "+patNum);
			}
			AssertKeepsTheGuide(GenerateWithoutSections(PAT_NUM_ALLERGIES),"Sections left out");
		}

		///<summary>Bug 97: only an allergy to a drug with a coded medication was in the document. Every other one was missing, and a chart with nothing else said "None".</summary>
		[TestMethod]
		public void SummaryOfCare_EveryAllergyIsInIt_ByName() {
			string xml=Generate(PAT_NUM_ALLERGIES);
			List<string> listRows=GetRows(xml,"2.6.1");
			CollectionAssert.AreEqual(new[] { "Latex","Penicillin","990001 - TEST coded medication","990004 - Amoxicillin (UNII TESTUNII01)","Allergy without a name","TESTUNII02 - Peanut",
				"TEST family of brands (990003 - TEST brand)","TEST pain relievers (Penicillin)","TEST medication gone","Milk","TEST reaction","Shellfish","Nickel","Adhesive","No known allergies","Allergy without a name",
				"TESTUNII03 - TEST sensitivity (Penicillin)" },listRows.Select(x => x.Split(new[] { " | " },StringSplitOptions.None)[0]).ToList());
			Assert.AreEqual("Latex | Rash |  | Active",listRows[0]);
			Assert.AreEqual("TESTUNII02 - Peanut | Hives | 414285001 - Food allergy (disorder) | Inactive",listRows[5]);
			//The coded part: one entry each, the code where there is one, else the words of the readable part.
			List<XmlNode> listCodes=Select(xml,"//h:observation[h:templateId/@root='"+T+"4.7']/h:participant//h:playingEntity/h:code");
			CollectionAssert.AreEqual(new[] { "UNK:Latex","UNK:Penicillin","990001:","990004:","UNK:Allergy without a name","TESTUNII02:","990003:TEST family of brands","UNK:TEST pain relievers (Penicillin)",
				"UNK:TEST medication gone","UNK:Milk","UNK:TEST reaction","UNK:Shellfish","UNK:Nickel","UNK:Adhesive","UNK:No known allergies","UNK:Allergy without a name","TESTUNII03:" },
				listCodes.Select(x => Attribute(x,"nullFlavor")+Attribute(x,"code")+":"+x.InnerText).ToList());
			Assert.AreEqual("TESTUNII01",listCodes[3].SelectSingleNode("*[local-name()='translation']/@code")?.Value);
			//A type that nobody chose is the general one, and each type has its own code.
			CollectionAssert.AreEqual(new[] { "420134006","416098002","419199007","416098002","420134006","414285001","419511003","59037007","416098002","235719002","420134006","418471000","418038007","419199007","420134006",
				"420134006","416098002" },Select(xml,"//h:observation[h:templateId/@root='"+T+"4.7']/h:value/@code").Select(x => x.Value).ToList());
			foreach(SnomedAllergy snomedAllergy in Enum.GetValues(typeof(SnomedAllergy)).Cast<SnomedAllergy>().Where(x => x!=SnomedAllergy.None)) {
				StringAssert.Contains(xml,"<value xsi:type=\"CD\" code=\""+AllergyDefs.GetSnomedAllergyDesc(snomedAllergy).Split(' ')[0]+"\"","The readable part and the coded one name the same type: "+snomedAllergy);
			}
			//When it began: the day of the reaction, never the day the row was changed. Only what has ended has a high.
			CollectionAssert.AreEqual(new[] { "20190405","UNK","20200607","UNK","20200607","20180203 UNK","UNK" },
				Select(xml,"//h:observation[h:templateId/@root='"+T+"4.7']/h:effectiveTime").Take(7).Select(GetInterval).ToList());
			CollectionAssert.AreEqual(new[] { "20190405","UNK","20200607","UNK","20200607","20180203","UNK" },
				Select(xml,"//h:observation[h:templateId/@root='"+T+"4.9']/h:effectiveTime").Take(7).Select(GetInterval).ToList());
			CollectionAssert.AreEqual(new[] { "20250101","20250102","20250103","20250104","20250105","UNK 20250106","20250107" },
				Select(xml,"//h:act[h:templateId/@root='"+T+"4.30']/h:effectiveTime").Take(7).Select(GetInterval).ToList());
		}

		///<summary>The value or nullFlavor of an effectiveTime, or of its low and high.</summary>
		private static string GetInterval(XmlNode xmlNode) {
			string own=Attribute(xmlNode,"value")+Attribute(xmlNode,"nullFlavor");
			return own!="" ? own : string.Join(" ",xmlNode.ChildNodes.Cast<XmlNode>().Select(x => Attribute(x,"value")+Attribute(x,"nullFlavor")));
		}

		///<summary>Bug 98: a problem of another type than "Problem" was missing.  Bug 99: the coded part gave every problem the status of the last one, and an active one an end.</summary>
		[TestMethod]
		public void SummaryOfCare_EveryProblemIsInIt_WithItsOwnStatus() {
			string xml=Generate(PAT_NUM_PROBLEMS_MEDICATIONS);
			CollectionAssert.AreEqual(new[] { "TEST0302 - TEST heart problem | 20210102 | 20210304 | Active","TEST0303 - TEST second problem | 20200102 | 20200203 | Resolved","TEST problem without a code | 20220102 |  | Active",
				"TESTICD1 - TEST problem with ICD codes | 20220203 |  | Active","Problem without a name (TEST note of the problem) | 20220304 |  | Active","TEST0303 - TEST second problem |  |  | Inactive",
				"TEST problem without a code |  |  | Active","TEST0302 - TEST heart problem | 20240203 | 20240102 | Resolved" },GetRows(xml,"2.5.1"));
			CollectionAssert.AreEqual(new[] { "active 55561003 20210102","completed 413322009 20200102 20200203","active 55561003 20220102","active 55561003 20220203","active 55561003 20220304","completed 73425007 UNK UNK",
				"active 55561003 UNK","completed 413322009 20240203 UNK" },GetProblemStatuses(xml));
			CollectionAssert.AreEqual(new[] { "55607006","55607006","282291009","64572001","55607006","55607006","TESTTYPE1","55607006" },
				Select(xml,"//h:act[h:templateId/@root='"+T+"4.3']/h:entryRelationship/h:observation/h:code/@code").Select(x => x.Value).ToList());
			CollectionAssert.AreEqual(new[] { "completed 413322009 20200102 UNK","active 55561003 20210102" },GetProblemStatuses(Generate(PAT_NUM_PROBLEMS_OTHER_ORDER)));
			//A code of another system is a translation, ICD-10 first.
			XmlNode xmlNodeIcd=Select(xml,"//h:act[h:templateId/@root='"+T+"4.3']/h:entryRelationship/h:observation/h:value")[3];
			Assert.AreEqual("OTH",Attribute(xmlNodeIcd,"nullFlavor"));
			CollectionAssert.AreEqual(new[] { "TEST problem with ICD codes","TESTICD1","TESTICD9" },xmlNodeIcd.ChildNodes.Cast<XmlNode>().Select(x => x.InnerText+Attribute(x,"code")).ToList());
			//What has a functional status stands in its own section.
			Assert.AreEqual(4,GetRows(xml,"2.14").Count);
		}

		///<summary>Bug 121: the readable table of the functional status showed a problem that has only an ICD code by its name alone, unlike the table of the problems.</summary>
		[TestMethod]
		public void SummaryOfCare_AFunctionalStatusWithAnIcdCodeOnly_ShowsTheCode() {
			string xml=Generate(PAT_NUM_PROBLEMS_OTHER_ORDER);
			CollectionAssert.AreEqual(new[] { "TESTICD2 - TEST hearing | 20230102 | Completed","TESTICD8 - TEST attention | 20230203 | Completed" },GetRows(xml,"2.14"));
			//The coded part has it as a translation, as before.
			CollectionAssert.AreEqual(new[] { "4.68 OTH TESTICD2","4.73 OTH TESTICD8" },Select(xml,"//h:section[h:templateId/@root='"+T+"2.14']/h:entry/h:observation").Select(x => {
				XmlNode xmlNodeValue=x.ChildNodes.Cast<XmlNode>().Single(y => y.LocalName=="value");
				return Attribute(x.FirstChild!,"root").Substring(T.Length)+" "+Attribute(xmlNodeValue,"nullFlavor")+" "+string.Join(",",xmlNodeValue.ChildNodes.Cast<XmlNode>().Select(y => Attribute(y,"code")).Where(y => y!=""));
			}).ToList());
			//With a SNOMED CT code, or without any, the row is what it was.
			CollectionAssert.AreEqual(new[] { true,false,true,false },GetRows(Generate(PAT_NUM_PROBLEMS_MEDICATIONS),"2.14").Select(x => x.StartsWith("TEST0302 - ",StringComparison.Ordinal)).ToList());
		}

		private static List<string> GetProblemStatuses(string xml) {
			Load(xml,out XmlNamespaceManager xmlNamespaceManager);
			return Select(xml,"//h:act[h:templateId/@root='"+T+"4.3']").Select(x => {
				string interval=GetInterval(x.SelectSingleNode("h:effectiveTime",xmlNamespaceManager)!);
				Assert.AreEqual(interval,GetInterval(x.SelectSingleNode("h:entryRelationship/h:observation/h:effectiveTime",xmlNamespaceManager)!),"the act and the observation");
				return x.SelectSingleNode("h:statusCode/@code",xmlNamespaceManager)!.Value+" "+x.SelectSingleNode(".//h:observation[h:templateId/@root='"+T+"4.6']/h:value/@code",xmlNamespaceManager)!.Value+" "+interval;
			}).ToList();
		}

		///<summary>Bug 100: a medication whose row is gone had no name, and one that was stopped went out as active.</summary>
		[TestMethod]
		public void SummaryOfCare_EveryMedicationIsInIt_StoppedOnesAsCompleted() {
			string xml=Generate(PAT_NUM_PROBLEMS_MEDICATIONS);
			List<XmlNode> listEntries=Select(xml,"//h:substanceAdministration[h:templateId/@root='"+T+"4.16']");
			CollectionAssert.AreEqual(new[] { "completed 20230102 20230203","active 20240102 UNK","active 20240203 UNK","active 20240304 UNK","active 20240405 UNK","active 20240506 20991231","active 20240607 UNK","active UNK UNK",
				"completed 20240809 UNK" },listEntries.Select(x => Attribute(x.ChildNodes.Cast<XmlNode>().First(y => y.LocalName=="statusCode"),"code")
					+" "+GetInterval(x.ChildNodes.Cast<XmlNode>().First(y => y.LocalName=="effectiveTime"))).ToList());
			List<string> listRows=GetRows(xml,"2.1.1");
			Assert.AreEqual(9,listRows.Count);
			foreach((int index,string name) in new[] { (2,"Penicillin"),(3,"TEST medication of a prescription"),(4,"TEST description only"),(6,"Medication without a name"),(7,"TEST brand"),(8,"20240708") }) {
				StringAssert.Contains(listRows[index],name);
			}
		}

		///<summary>What the program sends, it reads back: every allergy, medication and problem, by its name and with its status.  The functional status section is not read by the import.  A
		///medication's "completed" without an end, which other programs use for the prescription, is read as going on, and the user is told.</summary>
		[TestMethod]
		public void SummaryOfCare_ReadByTheOwnImport_IsWhole() {
			XmlDocument xmlDocument=Load(Generate(PAT_NUM_ALLERGIES),out XmlNamespaceManager _);
			List<Allergy> listAllergies=new List<Allergy>();
			List<AllergyDef> listAllergyDefs=new List<AllergyDef>();
			Assert.AreEqual(0,EhrCCD.GetListAllergies(xmlDocument,listAllergies,listAllergyDefs,new List<Medication>()));
			static string Describe(Allergy allergy,AllergyDef? allergyDef) {
				SnomedAllergy snomedAllergy=allergyDef==null || allergyDef.SnomedType==SnomedAllergy.None ? SnomedAllergy.AdverseReactions : allergyDef.SnomedType;//The general one for none.
				string name=string.IsNullOrEmpty(allergyDef?.Description) ? "Allergy without a name" : allergyDef.Description;
				name=name=="TEST pain relievers" ? "TEST pain relievers (Penicillin)" : name;//The words of the document have both names.
				return name+", "+snomedAllergy+", "+allergy.Reaction+", "+allergy.StatusIsActive+", "+allergy.DateAdverseReaction.ToString("yyyyMMdd");
			}
			CollectionAssert.AreEqual(Allergies.Refresh(PAT_NUM_ALLERGIES).Select(x => AllergyDefs.GetOne(x.AllergyDefNum)?.UniiCode??"").ToList(),listAllergyDefs.Select(x => x.UniiCode).ToList(),"The UNII too (bug 117).");
			CollectionAssert.AreEqual(Allergies.Refresh(PAT_NUM_ALLERGIES).Select(x => Describe(x,AllergyDefs.GetOne(x.AllergyDefNum))).ToList(),listAllergies.Select((x,i) => Describe(x,listAllergyDefs[i])).ToList());
			xmlDocument=Load(Generate(PAT_NUM_PROBLEMS_MEDICATIONS),out XmlNamespaceManager _);
			List<MedicationPat> listMedicationPats=new List<MedicationPat>();
			List<MedicationPat> listMarkedCompleted=new List<MedicationPat>();
			Assert.AreEqual(0,EhrCCD.GetListMedicationPats(xmlDocument,listMedicationPats,listMarkedCompleted));
			Assert.AreEqual(0,listMarkedCompleted.Count,"The one that is completed with an unknown end is there twice, and the row that is taken stays (bug 116).");
			//One row of each medication: Amoxicillin was stopped once and is taken again, and the one that is taken stays (bug 105).
			CollectionAssert.AreEqual(new[] { "Amoxicillin 990004 True","Penicillin 0 True","TEST medication of a prescription 990005 True","TEST description only 0 True","TEST coded medication 990001 True",
				"Medication without a name 0 True","TEST brand 990003 True" },listMedicationPats.Select(x => x.MedDescript+" "+x.RxCui+" "+MedicationPats.IsMedActive(x)).ToList());
			List<Disease> listDiseases=new List<Disease>();
			List<DiseaseDef> listDiseaseDefs=new List<DiseaseDef>();
			Assert.AreEqual(0,EhrCCD.GetListDiseases(xmlDocument,listDiseases,listDiseaseDefs));
			CollectionAssert.AreEqual(new[] { "TEST heart problem Active","TEST second problem Resolved","TEST problem without a code Active","TEST problem with ICD codes Active","Problem without a name (TEST note of the problem) Active",
				"TEST second problem Inactive","TEST problem without a code Active","TEST heart problem Resolved" },listDiseases.Select((x,i) => listDiseaseDefs[i].DiseaseName+" "+x.ProbStatus).ToList());
		}

		///<summary>Bug 101: an empty chart said "None" and had an entry with empty codes. It says that nothing is recorded, and the entry that no information is given.</summary>
		[TestMethod]
		public void SummaryOfCare_OfAnEmptyChart_SaysThatNothingIsRecorded() {
			string xml=Generate(PAT_NUM_EMPTY);
			foreach((string section,string entry) in new[] { ("2.6.1","act"),("2.5.1","act"),("2.1.1","substanceAdministration") }) {
				string xpath="//h:section[h:templateId/@root='"+T+section+"']";
				Assert.AreEqual("",Attribute(Select(xml,xpath).Single(),"nullFlavor"),"The entry says it, not the section.");
				Assert.AreEqual("None recorded",Select(xml,xpath+"/h:text").Single().InnerText);
				Assert.AreEqual("NI",Attribute(Select(xml,xpath+"/h:entry/h:"+entry).Single(),"nullFlavor"));
			}
			Assert.AreEqual(0,Select(xml,"//h:act[h:templateId/@root='"+T+"4.3']//h:high").Count,"A problem with an end would have been one.");
		}

		private static string GenerateWithoutSections(long patNum) {
			return EhrCCD.GenerateClinicalSummary(Patients.GetPat(patNum),false,false,false,false,false,false,false,false,false,false,false,false,"",DateTime.MinValue,out string _);
		}

		///<summary>Bug 101: a section that the user left out said "None" as well.</summary>
		[TestMethod]
		public void ClinicalSummary_ASectionLeftOut_SaysSo() {
			foreach(long patNum in new[] { PAT_NUM_ALLERGIES,PAT_NUM_EMPTY }) {//The same, whatever the chart holds.
				string xml=GenerateWithoutSections(patNum);
				foreach(string section in new[] { "2.6.1","2.5.1","2.1.1","2.22.1","2.14","2.2.1","2.10","2.7.1","2.3.1","2.17","2.4.1" }) {
					Assert.AreEqual("Not included in this document",Select(xml,"//h:section[h:templateId/@root='"+T+section+"']/h:text").Single().InnerText,section);
				}
				List<XmlNode> listEntries=Select(xml,"//h:section/h:entry/*");
				Assert.AreEqual(8,listEntries.Count,"one entry in each section that must have one");
				Assert.IsTrue(listEntries.All(x => Attribute(x,"nullFlavor")=="MSK"));
				Assert.AreEqual(0,Select(xml,"//h:section/h:entry//*[@nullFlavor!='MSK']").Count,"Nothing says that the chart was looked up.");
				XmlDocument xmlDocument=Load(xml,out XmlNamespaceManager _);
				List<Allergy> listAllergies=new List<Allergy>();
				Assert.AreEqual(0,EhrCCD.GetListAllergies(xmlDocument,listAllergies,new List<AllergyDef>(),new List<Medication>()));
				List<MedicationPat> listMedicationPats=new List<MedicationPat>();
				Assert.AreEqual(0,EhrCCD.GetListMedicationPats(xmlDocument,listMedicationPats));
				List<Disease> listDiseases=new List<Disease>();
				Assert.AreEqual(0,EhrCCD.GetListDiseases(xmlDocument,listDiseases,new List<DiseaseDef>()));
				Assert.AreEqual(0,listAllergies.Count+listMedicationPats.Count+listDiseases.Count);
			}
		}

		///<summary>Bug 102: a result that is no number had no value, and every result was normal.</summary>
		[TestMethod]
		public void SummaryOfCare_EveryResultHasItsValueAndItsFlag() {
			string xml=Generate(PAT_NUM_OTHER_SECTIONS);
			CollectionAssert.AreEqual(new[] { "PQ 250.5 mg/dL","ST TEST no growth","CD TEST0302","CD OTH TEST own finding","ST >200 mg/dL","ST 1:128","ST 20250331","PQ 3 mg/dL","PQ 4 g","ST TEST text","ST 7","PQ 8 g","PQ UNK" },
				Select(xml,"//h:observation[h:templateId/@root='"+T+"4.2']/h:value").Select(x => string.Join(" ",new[] { Attribute(x,"xsi:type"),Attribute(x,"nullFlavor"),Attribute(x,"code"),Attribute(x,"value"),
					Attribute(x,"unit"),x.InnerText }.Where(y => y!=""))).ToList());
			CollectionAssert.AreEqual(new[] { "H","A","HH","L","TESTFLAG",">" },
				Select(xml,"//h:interpretationCode").Select(x => Attribute(x,"code")+x.InnerText).ToList(),"The laboratory's own flags, none where it sent none.");
			List<string> listResults=GetRows(xml,"2.3.1");
			Assert.AreEqual(13,listResults.Count,"All but the one that does not say what was tested.");
			StringAssert.Contains(listResults[0],"250.5 mg/dL | H");
			StringAssert.Contains(listResults[8],"L TESTLOCAL2 | TEST own test");
			XmlNode xmlNodeOwn=Select(xml,"//h:observation[h:templateId/@root='"+T+"4.2']/h:code")[8];
			Assert.AreEqual("OTH TEST own test",Attribute(xmlNodeOwn,"nullFlavor")+" "+xmlNodeOwn.InnerText);
		}

		///<summary>Bug 103: what is in no code list of the standard was missing or had no name, and a row that is gone stopped the document.</summary>
		[TestMethod]
		public void SummaryOfCare_ProceduresVaccinesEncountersSmoking_AreInItByName() {
			string xml=Generate(PAT_NUM_OTHER_SECTIONS);
			List<XmlNode> listProcedures=Select(xml,"//h:procedure[h:templateId/@root='"+T+"4.14']/h:code");
			CollectionAssert.AreEqual(new[] { "TESTOWN1 - TEST service of the practice","Procedure without a name","TESTOWN1 - TEST service of the practice","TEST service with a code of HCPCS" },
				listProcedures.Select(x => Attribute(x,"displayName")+x.InnerText).ToList());
			Assert.AreEqual("TESTOWN1",listProcedures[0].SelectSingleNode("*[local-name()='translation']/@code")?.Value);
			Assert.AreEqual("2.16.840.1.113883.6.285",Attribute(listProcedures[3],"codeSystem"));
			CollectionAssert.AreEqual(new[] { "TEST vaccine of the list","TEST vaccine without a code","TEST vaccine of another list","Vaccine without a name" },
				Select(xml,"//h:substanceAdministration[h:templateId/@root='"+T+"4.52']//h:manufacturedMaterial/h:code").Select(x => Attribute(x,"displayName")+x.InnerText).ToList());
			List<string> listEncounters=GetRows(xml,"2.22.1");
			Assert.AreEqual(4,listEncounters.Count);
			StringAssert.Contains(listEncounters[0],"TEST9999");
			StringAssert.Contains(listEncounters[1],"TEST diagnosis of the list");
			StringAssert.StartsWith(listEncounters[2]," | ","The provider is gone.");
			//Bug 119: what kind of visit it was is not in the chart, so no code says it.
			foreach(long patNum in new[] { PAT_NUM_OTHER_SECTIONS,PAT_NUM_EMPTY }) {
				foreach(XmlNode xmlNode in Select(Generate(patNum),"//h:encounter[h:templateId/@root='"+T+"4.49']/h:code")) {
					Assert.AreEqual("nullFlavor=\"UNK\"",string.Join(" ",xmlNode.Attributes!.Cast<XmlAttribute>().Select(x => x.OuterXml)));
				}
			}
			//Without a date first, in the order they were written down. Two of one day: the first ends that day, never before it began. The last one, of a former smoker, has an end that is not known.
			CollectionAssert.AreEqual(new[] { "UNK UNK","UNK 20250104","20250105 20250105","20250105 20250106","20250107 20250107","20250108 UNK" },
				Select(xml,"//h:observation[h:templateId/@root='"+T+"4.78']/h:effectiveTime").Select(GetInterval).ToList());
			CollectionAssert.AreEqual(new[] { "","to 20250104","20250105 to 20250105","20250105 to 20250106","20250107 to 20250107","20250108" },GetRows(xml,"2.17").Select(x => x.Split(new[] { " | " },StringSplitOptions.None)[2]).ToList());
		}

		///<summary>Bug 104: every vital sign was called "Height" and had a unit that is none of UCUM.</summary>
		[TestMethod]
		public void SummaryOfCare_EachVitalSignHasItsOwnNameAndUnit() {
			string xml=Generate(PAT_NUM);
			string xpath="//h:observation[h:templateId/@root='"+T+"4.27']";
			CollectionAssert.AreEqual(new[] { "Height","Weight Measured","BMI (Body Mass Index)","BP Systolic","BP Diastolic" },Select(xml,xpath+"/h:code/@displayName").Take(5).Select(x => x.Value).ToList());
			CollectionAssert.AreEquivalent(new[] { "[in_i]","[lb_av]","kg/m2","mm[Hg]" },Select(xml,xpath+"/h:value/@unit").Select(x => x.Value).Distinct().ToList());
		}

		///<summary>Bug 118: height and weight were rounded to whole numbers in both parts.  Two decimals, a tie away from zero, from the decimal digits as they are stored: 65.125 is exact in the
		///computer's binary numbers too, 70.015 is a little less there.</summary>
		[TestMethod]
		public void SummaryOfCare_HeightAndWeight_StandAsInTheChart() {
			string xml=Generate(PAT_NUM_OTHER_SECTIONS);
			CollectionAssert.AreEqual(new[] { "65 in,,","65.13 in,130.26 lbs,21.6 kg/m2","70.02 in,," },GetRows(xml,"2.4.1").Select(x => string.Join(",",x.Split(new[] { " | " },StringSplitOptions.None).Skip(1).Take(3))).ToList());
			CollectionAssert.AreEqual(new[] { "65","UNK","UNK","UNK","UNK","65.13","130.26","21.6","UNK","UNK","70.02","UNK","UNK","UNK","UNK" },
				Select(xml,"//h:observation[h:templateId/@root='"+T+"4.27']/h:value").Select(x => Attribute(x,"value")+Attribute(x,"nullFlavor")).ToList());
			//Whatever the computer's own decimal sign is.
			System.Globalization.CultureInfo cultureInfo=System.Threading.Thread.CurrentThread.CurrentCulture;
			try {
				System.Threading.Thread.CurrentThread.CurrentCulture=new System.Globalization.CultureInfo("de-DE");
				CollectionAssert.IsSubsetOf(new[] { "65.13","130.26","21.6","70.02" },Select(Generate(PAT_NUM_OTHER_SECTIONS),"//h:observation[h:templateId/@root='"+T+"4.27']/h:value").Select(x => Attribute(x,"value")).ToList());
			}
			finally {
				System.Threading.Thread.CurrentThread.CurrentCulture=cultureInfo;
			}
		}

		///<summary>Bug 120: without an OID for patients the patient's id had an empty root, and a provider without an NPI an empty id.  With one, nothing changes.</summary>
		[TestMethod]
		public void SummaryOfCare_ThePatientsId_HasTheOidOfPatients_ElseSaysThatItIsNotKnown() {
			const string WARNING="No OID is set up for patients";
			List<string> GetPatientIds(out string warnings) {
				string xml=EhrCCD.GenerateSummaryOfCare(Patients.GetPat(PAT_NUM_EMPTY),out warnings);
				Assert.AreEqual(0,EhrCCD.GetListAllergies(Load(xml,out XmlNamespaceManager _),new List<Allergy>(),new List<AllergyDef>(),new List<Medication>()),"The own import reads it.");
				Assert.AreEqual(PAT_NUM_EMPTY,EhrCCD.GetCCDpat(Load(xml,out XmlNamespaceManager _)),"The patient of a received document is found by name and birth date.");
				return Select(xml,"//h:patientRole/h:id").Select(x => Attribute(x,"nullFlavor")+"|"+Attribute(x,"root")+"|"+Attribute(x,"extension")).ToList();
			}
			Assert.AreEqual("UNK||",GetPatientIds(out string warningsWithout)[0]);
			StringAssert.Contains(warningsWithout,WARNING);
			OIDInternal oidInternal=OIDInternals.GetForType(IdentifierType.Patient);
			oidInternal.IDRoot="2.999.1.2";
			try {
				OIDInternals.Update(oidInternal);
				Assert.AreEqual("|2.999.1.2|"+PAT_NUM_EMPTY,GetPatientIds(out string warningsWith)[0]);
				Assert.IsFalse(warningsWith.Contains(WARNING),warningsWith);
			}
			finally {
				oidInternal.IDRoot="";
				OIDInternals.Update(oidInternal);
			}
			List<XmlNode> listNpis=Select(Generate(PAT_NUM),"//h:id[@root='2.16.840.1.113883.4.6' and not(@extension)]");
			Assert.IsTrue(listNpis.Count>0,"The provider has no NPI.");
			Assert.IsTrue(listNpis.All(x => Attribute(x,"nullFlavor")=="UNK"));
		}

		///<summary>What cannot go in, or goes in without what the chart no longer has, is named where the windows show warnings.</summary>
		[TestMethod]
		public void SummaryOfCare_Warnings_NameWhatIsMissing() {
			static void AssertWarnings(long patNum,params string[] arrayTexts) {
				EhrCCD.GenerateSummaryOfCare(Patients.GetPat(patNum),out string warnings);
				foreach(string text in arrayTexts) {
					StringAssert.Contains(warnings,text);
				}
				if(arrayTexts.Length==0) {
					StringAssert.StartsWith(warnings,"No OID is set up for patients");
					Assert.IsFalse(warnings.Contains("\n"),warnings);
				}
			}
			AssertWarnings(PAT_NUM_OTHER_SECTIONS,"Encounter whose provider is no longer in the list of providers","Vaccine without a name","Procedure whose code is no longer in the list of procedure codes",
				"Laboratory result left out, because it does not say what was tested: 20250401 99 g","Smoking assessment left out, because it has no result","Smoking assessment without a date",
				"Code without a name, because it is not in the list of codes: SNOMEDCT TEST9999");
			AssertWarnings(PAT_NUM_ALLERGIES,"Allergy without a name, because it is no longer in the list of allergies","Allergy whose medication is no longer in the list of medications: TEST medication gone");
			AssertWarnings(PAT_NUM_PROBLEMS_MEDICATIONS,"Problem without a name, because it is no longer in the list of problems","Medication without a name");
			AssertWarnings(PAT_NUM_EMPTY);
			//An export of many patients says once what is about the setup, and everything about each patient.
			EhrCCD.GeneratePatientExport(Patients.GetPat(PAT_NUM_EMPTY),out string warningsFirst);
			bool isOidWarningShown=false;
			Assert.AreEqual(warningsFirst,EhrCCD.GetWarningsForNextPatient(warningsFirst,ref isOidWarningShown));
			Assert.AreEqual("",EhrCCD.GetWarningsForNextPatient(warningsFirst,ref isOidWarningShown));
			Assert.AreEqual("Medication without a name",EhrCCD.GetWarningsForNextPatient(warningsFirst+"\r\nMedication without a name",ref isOidWarningShown));
			Assert.AreEqual("",EhrCCD.GetWarningsForNextPatient("",ref isOidWarningShown));
		}
	}
}
