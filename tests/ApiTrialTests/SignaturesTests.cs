// How two encrypted signatures are compared (docs/specs/api-trial.md, 4.3), on rows made up here. No database.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;

namespace ApiTrialTests {
	[TestClass]
	[DoNotParallelize]
	public class SignaturesTests {
		private const string NOTE="Shade A2.\nSensitive to cold.";
		private static readonly DateTime _dateTime=new DateTime(2026,3,2,10,0,0);
		private static readonly Dictionary<string,TableShape> _dictShapes=new[] {
			new TableShape("procnote",new[] { "ProcNoteNum","ProcNum","UserNum","Note","Signature","UserNum2","Signature2" },new[] { "ProcNoteNum" },true),
			new TableShape("procedurelog",new[] { "ProcNum","ProcDate","DateEntryC" },new[] { "ProcNum" },true),
			new TableShape("procgroupitem",new[] { "ProcGroupItemNum","ProcNum","GroupNum" },new[] { "ProcGroupItemNum" },true),
			new TableShape("treatplan",new[] { "TreatPlanNum","DateTP","Note","SignatureText","SignaturePracticeText","Signature" },new[] { "TreatPlanNum" },true),
			new TableShape("document",new[] { "DocNum","PatNum","FileName","Note","Signature" },new[] { "DocNum" },true),
			new TableShape("patient",new[] { "PatNum","ImageFolder" },new[] { "PatNum" },true),
			new TableShape("sheetfield",new[] { "SheetFieldNum","SheetNum","FieldType","FieldValue" },new[] { "SheetFieldNum" },true),
			new TableShape("eformfield",new[] { "EFormFieldNum","EFormNum","FieldType","ItemOrder","ValueString" },new[] { "EFormFieldNum" },true),
			new TableShape("proctp",new[] { "ProcTPNum","TreatPlanNum","ItemOrder","Descript","PatAmt" },new[] { "ProcTPNum" },true),
		}.ToDictionary(x => x.Name);

		///<summary>One side: a table that gets the row, and the tables that were there.</summary>
		private static SideResult MakeSide(string table,string[] arrayValues,Dictionary<string,string[][]>? dictThere=null) {
			return MakeSide(table,new[] { arrayValues },dictThere);
		}

		private static SideResult MakeSide(string table,string[][] arrayRowsNow,Dictionary<string,string[][]>? dictThere=null) {
			TableRows Make(string name,IEnumerable<string[]> rows) {
				return new TableRows(_dictShapes[name],rows.Select(x => new Row(_dictShapes[name],x)));
			}
			SideResult sideResult=new SideResult { Start=_dateTime,End=_dateTime.AddSeconds(1),
				FuncGetRows=x => dictThere!=null && dictThere.TryGetValue(x,out string[][]? arrayRows) ? Make(x,arrayRows) : null };
			sideResult.Add(Make(table,new string[0][]),Make(table,arrayRowsNow));
			return sideResult;
		}

		private static List<Difference> Compare(SideResult sideResultA,SideResult sideResultB,out List<string> listNotes) {
			ColumnRules columnRules=new ColumnRules();
			columnRules.Add("procnote","Signature",new ColumnRule(ColumnKind.Signature));
			columnRules.Add("procnote","Signature2",new ColumnRule(ColumnKind.Signature));
			columnRules.Add("treatplan","Signature",new ColumnRule(ColumnKind.Signature));
			columnRules.Add("document","Signature",new ColumnRule(ColumnKind.Signature));
			columnRules.Add("sheetfield","FieldValue",new ColumnRule(ColumnKind.Signature,Array.Empty<string>(),"FieldType","9"));
			columnRules.Add("eformfield","ValueString",new ColumnRule(ColumnKind.Signature,Array.Empty<string>(),"FieldType","5"));
			columnRules.Add("procnote","Note",new ColumnRule(ColumnKind.Text));
			Comparer comparer=new Comparer(columnRules,new KeyPairs());
			List<Difference> listDifferences=comparer.Compare(sideResultA,sideResultB);
			listNotes=comparer.Notes;
			return listDifferences;
		}

		private static List<Difference> Compare(string signatureA,string signatureB,string noteB=NOTE) {
			return Compare(MakeSide("procnote",new[] { "1","5","7",NOTE,signatureA,"0","" }),MakeSide("procnote",new[] { "9","5","7",noteB,signatureB,"0","" }),out _);
		}

		private static string Sign(string keyText,string who,DateTime? dateTime=null) {
			using SignatureBox signatureBox=new SignatureBox();
			signatureBox.SetAutoKeyData(keyText);
			if(dateTime==null) {
				signatureBox.SetPointList(new List<PointF> { new PointF(who.Length,6),new PointF(18,14),new PointF(0,0) });
			}
			else {
				signatureBox.SetDigitalSig("Digitally Signed by "+who+"\r\nDate Signed: "+dateTime.Value.ToString(new CultureInfo("en-US")));
			}
			return signatureBox.GetSigString();
		}

		[TestMethod]
		public void Electronic_WithTheTimeOfTheWrite_IsTheSame() {
			string signatureA=Sign(NOTE+"7","Dr. Example",_dateTime);
			string signatureB=Sign(NOTE+"7","Dr. Example",_dateTime.AddSeconds(1));
			Assert.AreNotEqual(signatureA,signatureB);
			Assert.AreEqual(0,Compare(signatureA,signatureB).Count);
			Difference difference=Compare(signatureA,Sign(NOTE+"7","Dr. Example",_dateTime.AddDays(-1))).Single();
			Assert.AreEqual("Signature",difference.Column);
			StringAssert.Contains(difference.ValueB,"3/1/2026");
			StringAssert.Contains(Compare(signatureA,Sign(NOTE+"7","Dr. Other",_dateTime)).Single().ValueB,"Dr. Other");
			Assert.AreEqual("",Compare(signatureA,"").Single().ValueB,"one side has none");
		}

		[TestMethod]
		public void Drawing_IsComparedByItsPoints_AndHasToBelongToItsRow() {
			string signature=Sign(NOTE+"7","A");
			Assert.AreEqual(0,Compare(signature,signature).Count);
			Assert.AreEqual(0,Compare(signature,Sign(NOTE+"7","A"),NOTE.Replace("\n","\r\n")).Count(x => x.Column=="Signature"),"the newlines of a note are no part of its key");
			Assert.AreEqual(1,Compare(signature,Sign(NOTE+"7","AB")).Count,"another drawing");
			Assert.AreEqual("invalid",Compare(signature,Sign("Another note."+"7","A")).Single().ValueB,"made for another text");
			Assert.AreEqual("invalid",Compare(signature,Sign(NOTE+"8","A")).Single().ValueB,"made for another person");
			SideResult[] arraySides=new[] { "1","9" }.Select(x => MakeSide("procnote",new[] { x,"5","7",NOTE,"abcd","0","" })).ToArray();
			Assert.AreEqual(0,Compare(arraySides[0],arraySides[1],out List<string> listNotes).Count);
			StringAssert.StartsWith(listNotes.Single(),"a signature that does not belong to its row");
		}

		[TestMethod]
		public void GroupNote_ByItsLinks_AndTheSecondSigner() {
			SideResult Make(string procNoteNum,string link) {
				Dictionary<string,string[][]> dictThere=new Dictionary<string,string[][]> {
					["procedurelog"]=new[] { new[] { "5","2026-03-02","2026-03-01" } },
					["procgroupitem"]=new[] { new[] { link,"3","5" },new[] { "99","4","6" } },
				};
				string key="03/02/202603/01/2026{0}"+NOTE+link;
				return MakeSide("procnote",new[] { procNoteNum,"5","7",NOTE,Sign(key.Replace("{0}","7"),"A"),"8",Sign(key.Replace("{0}","8"),"Dr. Example",_dateTime) },dictThere);
			}
			Assert.AreEqual(0,Compare(Make("1","30"),Make("9","77"),out List<string> listNotes).Count);
			Assert.AreEqual(0,listNotes.Count);
		}

		///<summary>Bound to what is in the picture's file and to its note: another file in the side's folder makes it invalid. Older versions left the file out.</summary>
		[TestMethod]
		public void Picture_ByItsFileAndItsNote() {
			string folder=Path.Combine(Path.GetTempPath(),"ApiTrialSignatures-"+Guid.NewGuid().ToString("N"));
			try {
				SideResult Make(string side,byte[] arraySigned,byte[] arrayFile,DateTime dateTime) {
					string folderSide=Path.Combine(folder,side);
					Directory.CreateDirectory(Path.Combine(folderSide,"E","Example5"));
					File.WriteAllBytes(Path.Combine(folderSide,"E","Example5","1.png"),arrayFile);
					using SignatureBox signatureBox=new SignatureBox();
					signatureBox.SetKeyString(Encoding.ASCII.GetString(MD5.HashData(arraySigned.Concat(Encoding.UTF8.GetBytes(NOTE)).ToArray())));
					signatureBox.SetDigitalSig("Digitally Signed by Dr. Example\r\nDate Signed: "+dateTime.ToString(new CultureInfo("en-US")));
					SideResult sideResult=MakeSide("document",new[] { "1","5","1.png",NOTE,signatureBox.GetSigString() },
						new Dictionary<string,string[][]> { ["patient"]=new[] { new[] { "5","Example5" } } });
					sideResult.FolderFiles=folderSide;
					return sideResult;
				}
				byte[] arrayPicture=new byte[] { 137,80,78,71 };
				SideResult sideResultA=Make("a",arrayPicture,arrayPicture,_dateTime);
				Assert.AreEqual(0,Compare(sideResultA,Make("b",arrayPicture,arrayPicture,_dateTime.AddSeconds(1)),out _).Count);
				Assert.AreEqual("invalid",Compare(sideResultA,Make("c",arrayPicture,new byte[] { 1 },_dateTime),out _).Single().ValueB,"another file");
				Assert.AreEqual(0,Compare(sideResultA,Make("d",new byte[1],arrayPicture,_dateTime),out _).Count,"signed without the file");
				SideResult MakeLetter(string side,byte[] arrayFile) {
					SideResult sideResult=Make(side,arrayPicture,arrayFile,_dateTime);
					using SignatureBox signatureBox=new SignatureBox();
					signatureBox.SetKeyString(Convert.ToHexString(MD5.HashData(arrayPicture)));
					signatureBox.SetPointList(new List<PointF> { new PointF(6,6),new PointF(18,14),new PointF(0,0) });
					SideResult sideResultLetter=MakeSide("document",new[] { "1","5","1.png",NOTE,signatureBox.GetSigString() },
						new Dictionary<string,string[][]> { ["patient"]=new[] { new[] { "5","Example5" } } });
					sideResultLetter.FolderFiles=sideResult.FolderFiles;
					return sideResultLetter;
				}
				Assert.AreEqual(0,Compare(MakeLetter("e",arrayPicture),MakeLetter("f",arrayPicture),out List<string> listNotes).Count);
				Assert.AreEqual(0,listNotes.Count,"A chart letter's is bound to its file alone.");
				Assert.AreEqual("invalid",Compare(MakeLetter("e",arrayPicture),MakeLetter("g",new byte[] { 1 }),out _).Single().ValueB);
			}
			finally {
				Directory.Delete(folder,true);
			}
		}

		///<summary>Bound to the other fields: a sheet's in the order of their keys, an eForm's in the order of the form.</summary>
		[TestMethod]
		public void Form_ByItsOtherFields() {
			SideResult MakeSheet(int keyFirst,string answer,DateTime dateTime) {
				return MakeSide("sheetfield",new[] {
					new[] { (keyFirst+2).ToString(),"5","9","0"+Sign("PatNum 5"+"Yes","Robin Example",dateTime) },
					new[] { (keyFirst+1).ToString(),"5","1",answer },
					new[] { keyFirst.ToString(),"5","3","PatNum 5" },
					new[] { (keyFirst+3).ToString(),"5","16","" },
					new[] { (keyFirst+4).ToString(),"6","1","Another sheet's" },
				});
			}
			Assert.AreEqual(0,Compare(MakeSheet(1,"Yes",_dateTime),MakeSheet(1,"Yes",_dateTime.AddSeconds(1)),out _).Count);
			Assert.AreEqual("invalid",Compare(MakeSheet(1,"Yes",_dateTime),MakeSheet(1,"No",_dateTime),out _).Single(x => x.ValueA!="Yes").ValueB,"made for another answer");
			SideResult MakeEForm(string answer) {
				return MakeSide("eformfield",new[] {
					new[] { "1","5","0","2",answer },
					new[] { "2","5","0","1","Robin " },
					new[] { "3","5","5","3","0"+Sign("Robin Yes","A") },
				});
			}
			Assert.AreEqual(0,Compare(MakeEForm("Yes"),MakeEForm("Yes"),out List<string> listNotes).Count);
			Assert.AreEqual(0,listNotes.Count);
			Assert.AreEqual("invalid",Compare(MakeEForm("Yes"),MakeEForm("No"),out _).Single(x => x.ValueA!="Yes").ValueB);
		}

		[TestMethod]
		public void TreatmentPlan_ByItsRowsInTheirOrder() {
			SideResult Make(string treatPlanNum,string amount) {
				string keyText=TreatPlans.GetHashStringForSignature("A note.20260302Robin ExampleFilling200.00Crown"+amount);
				using SignatureBox signatureBox=new SignatureBox();
				signatureBox.SetKeyString(keyText);
				signatureBox.SetPointList(new List<PointF> { new PointF(6,6),new PointF(18,14),new PointF(0,0) });
				return MakeSide("treatplan",new[] { treatPlanNum,"2026-03-02","A note.","Robin Example","",signatureBox.GetSigString() },new Dictionary<string,string[][]> {
					["proctp"]=new[] { new[] { "1",treatPlanNum,"2","Crown","1200" },new[] { "2",treatPlanNum,"1","Filling","200" },new[] { "3","555","0","Another plan's","1" } } });
			}
			Assert.AreEqual(0,Compare(Make("30","1200.00"),Make("77","1200.00"),out List<string> _).Count);
			Assert.AreEqual("invalid",Compare(Make("30","1200.00"),Make("77","1201.00"),out _).Single().ValueB);
		}
	}
}
