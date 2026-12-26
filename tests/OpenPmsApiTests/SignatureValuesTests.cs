// Fixed values of every kind of signature the program stores (MA-ROUTE-PROC, parity 59): what is signed, the exact text its key is made of, the points, and the signature as the
// program's own box writes it. The OpenPMS API takes SignatureValues/signatures.json into its tests, so that both make and open the same signatures. A signature that is stored
// must open for as long as the practice keeps it: when this test fails, the program changed how it signs, and the change is wrong. Made-up notes, names and numbers only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using BPROCTests;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.UI;
using SigMode=OpenPmsDental.UI.SignatureBoxWrapper.SigMode;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class SignatureValuesTests {
		///<summary>What the E button writes (SignatureBoxWrapper.butESign_Click), at a fixed time.</summary>
		private const string ELECTRONIC="Digitally Signed by Doctor Müller\r\nDate Signed: 3/4/2026 2:05:06 PM";
		///<summary>Two strokes, the pen lifted after each; a point between two pixels is kept to one decimal.</summary>
		private static readonly PointF[] _arrayPoints=new[] { new PointF(20,30),new PointF(60.5f,12.25f),new PointF(100,34),new PointF(0,0),new PointF(140,15),new PointF(150,20),new PointF(0,0) };
		private const string POINTS="20,30;60.5,12.3;100,34;0,0;140,15;150,20;0,0";
		private static readonly string _path=Path.Combine(ApiAreaTests.FindRepoRoot(),"tests","OpenPmsApiTests","SignatureValues","signatures.json");
		private readonly JsonArray _jsonArray=new JsonArray();

		///<summary>Writes the file when it is not there. It is never written again: delete it only to add a value, and look that the others stay as they were.</summary>
		[TestMethod]
		public void EverySignature_IsMadeAsItWasWrittenDown() {
			WindowRig.Run(() => {//in American English, as the key texts' dates are written
				AddNotes();
				AddCommlogs();
				AddPayPlans();
				AddTreatPlans();
				AddOrthoCharts();
				AddDocuments();
				AddChartLetters();
				AddSheetsAndEForms();
			});
			JsonObject jsonObject=new JsonObject {
				["About"]="Signatures as the program makes them (tests/OpenPmsApiTests/SignatureValuesTests.cs), of made-up rows, with American English dates and numbers. Signed: the values of the "
					+"row that go into the key. KeyText: the text that the program makes of them. KeyHashText: for the kinds that hash it first, the 16 characters of the MD5 of the text's UTF-8 bytes "
					+"read as ASCII, where every byte from 0x80 up is a question mark; a document's is over the bytes of the file and then the note; a chart letter's own is the MD5 of its file in "
					+"hexadecimal capitals, 32 characters. EncryptionKey: the bytes the box encrypts with (AES in CBC mode, an initialization vector of zeros, PKCS #7), in "
					+"hexadecimal. Points: what is encrypted, UTF-8. Stored: what the column holds.",
				["Values"]=_jsonArray,
			};
			string json=jsonObject.ToJsonString(new JsonSerializerOptions { WriteIndented=true,Encoder=JavaScriptEncoder.UnsafeRelaxedJsonEscaping }).Replace("\r\n","\n")+"\n";
			if(!File.Exists(_path)) {
				Directory.CreateDirectory(Path.GetDirectoryName(_path)!);
				File.WriteAllText(_path,json);
				Assert.Fail("The values were not there. They are written now, to "+_path+": look at them, commit them and run the test again.");
			}
			JsonArray jsonArrayStored=JsonNode.Parse(File.ReadAllText(_path))!["Values"]!.AsArray();
			CollectionAssert.AreEqual(jsonArrayStored.Select(GetName).ToList(),_jsonArray.Select(GetName).ToList());
			for(int i=0;i<_jsonArray.Count;i++) {
				Assert.AreEqual(jsonArrayStored[i]!.ToJsonString(),_jsonArray[i]!.ToJsonString(),GetName(_jsonArray[i]));
			}
		}

		private static string GetName(JsonNode? jsonNode) {
			return jsonNode!["Kind"]+": "+jsonNode["Case"];
		}

		#region Kinds
		private static readonly (string name,string note)[] _arrayNotes=new[] { ("plain","Two surfaces."),("a line end and letters outside ASCII","Größe geprüft.\r\nSeñora Peña agreed.") };

		private void AddNotes() {
			foreach((string name,string note) in _arrayNotes) {
				AddNote(name,note);
			}
			AddNote("signed with the E button","Two surfaces.",isElectronic:true);
			List<ProcGroupItem> listProcGroupItems=new List<ProcGroupItem> { new ProcGroupItem { ProcGroupItemNum=31 },new ProcGroupItem { ProcGroupItemNum=30 } };//by procedure, not by their own number
			foreach((string name,string note) in _arrayNotes) {
				Procedure procedure=NewProcedure(note,userNum:7);
				procedure.UserNum2=8;
				procedure.ProcDate=new DateTime(2026,3,4);
				procedure.DateEntryC=new DateTime(2026,12,15);
				JsonObject Signed(string column,long userNum) => new JsonObject { ["ProcDate"]="2026-03-04",["DateEntryC"]="2026-12-15",[column]=userNum,["Note"]=note,["ProcGroupItemNums"]=new JsonArray(31,30) };
				Add("Group note",name,Signed("UserNum",7),SigMode.Default,GroupNotes.GetSignatureKey(procedure,listProcGroupItems));
				Add("Group note, second signature",name,Signed("UserNum2",8),SigMode.Default,GroupNoteSignatures.GetSignatureKey2(procedure,listProcGroupItems));
			}
			foreach((string name,string text) in _arrayNotes) {
				//As FormProcNoteAppend.butSave_Click puts it together.
				DateTime dateTime=new DateTime(2026,3,4,14,5,6);
				string note="Shade A2.\r\n"+dateTime.ToShortDateString()+" "+dateTime.ToShortTimeString()+" doctor7:  "+text;
				Add("Line added to a locked note",name,new JsonObject { ["Note"]=note,["UserNum"]=7 },SigMode.Default,Procedures.GetSignatureKeyData(NewProcedure(note,userNum:7)));
			}
		}

		private void AddNote(string name,string note,bool isElectronic=false) {
			Add("Procedure note",name,new JsonObject { ["Note"]=note,["UserNum"]=7 },SigMode.Default,Procedures.GetSignatureKeyData(NewProcedure(note,userNum:7)),isElectronic:isElectronic);
		}

		///<summary>Not with new: that reads settings of the database.</summary>
		private static Procedure NewProcedure(string note,long userNum) {
			Procedure procedure=(Procedure)RuntimeHelpers.GetUninitializedObject(typeof(Procedure));
			procedure.Note=note;
			procedure.UserNum=userNum;
			return procedure;
		}

		private void AddCommlogs() {
			foreach((string name,string note) in _arrayNotes) {
				Commlog commlog=new Commlog { UserNum=7,CommDateTime=new DateTime(2026,1,2,15,4,5),Mode_=CommItemMode.InPerson,SentOrReceived=CommSentOrReceived.Received,Note=note };
				//The window's own, without opening it.
				FrmCommItem frmCommItem=(FrmCommItem)RuntimeHelpers.GetUninitializedObject(typeof(FrmCommItem));
				WindowRig.Set(frmCommItem,"_commlog",commlog);
				string keyText=(string)typeof(FrmCommItem).GetMethod("GetSignatureKey",BindingFlags.Instance|BindingFlags.NonPublic)!.Invoke(frmCommItem,null)!;
				Add("Commlog",name,new JsonObject { ["UserNum"]=7,["CommDateTime"]="2026-01-02 15:04:05",["Mode_"]="InPerson",["SentOrReceived"]="Received",["Note"]=note },SigMode.Default,keyText);
			}
		}

		private void AddPayPlans() {
			Patient patient=new Patient { FName="José",Preferred="",LName="Example" };
			Patient patientGuarantor=new Patient { FName="Maria",Preferred="Mia",LName="Sample" };
			foreach(PayPlan payPlan in new[] {
				new PayPlan { APR=0,NumberOfPayments=12,PayAmt=100,ChargeFrequency=PayPlanFrequency.Monthly },
				new PayPlan { APR=7.25,NumberOfPayments=0,PayAmt=1250.5,ChargeFrequency=PayPlanFrequency.EveryOtherWeek,IsDynamic=true } })
			{
				string keyText=PayPlans.GetKeyDataStringForSignature(payPlan,patient,patientGuarantor);
				Add("Payment plan",payPlan.IsDynamic ? "dynamic" : "with fixed charges",new JsonObject { ["APR"]=payPlan.APR,["NumberOfPayments"]=payPlan.NumberOfPayments,["PayAmt"]=payPlan.PayAmt,
					["ChargeFrequency"]=payPlan.ChargeFrequency.ToString(),["Patient"]=patient.GetNameFirstOrPrefL(),["Guarantor"]=patientGuarantor.GetNameFirstOrPrefL() },
					SigMode.Default,keyText,PayPlans.GetHashStringForSignature(keyText),funcStore:(signatureBoxWrapper,keyData) => {
						SignatureBoxSaves.SetPayPlanSignature(payPlan,signatureBoxWrapper,keyData);
						return payPlan.Signature;
					});
			}
		}

		private void AddTreatPlans() {
			List<ProcTP> listProcTPs=new List<ProcTP> { new ProcTP { Descript="Crown",PatAmt=1172.78 },new ProcTP { Descript="Füllung",PatAmt=0.15 },new ProcTP { Descript="Credit",PatAmt=-0.001 } };
			foreach((string name,string note) in _arrayNotes) {
				TreatPlan treatPlan=new TreatPlan { Note=note,DateTP=new DateTime(2026,3,4),SignatureText="Mia Sample",SignaturePracticeText="Doctor Müller" };
				string keyText=TreatPlans.GetKeyDataForSignatureHash(treatPlan,listProcTPs);
				string keyHashText=TreatPlans.GetKeyDataForSignatureSaving(treatPlan,listProcTPs);
				Add("Treatment plan",name,new JsonObject { ["Note"]=note,["DateTP"]="2026-03-04",["SignatureText"]=treatPlan.SignatureText,["SignaturePracticeText"]=treatPlan.SignaturePracticeText,
					["Rows"]=new JsonArray(listProcTPs.Select(x => (JsonNode)new JsonObject { ["Descript"]=x.Descript,["PatAmt"]=x.PatAmt }).ToArray()) },SigMode.TreatPlan,keyText,keyHashText);
			}
		}

		private void AddOrthoCharts() {
			foreach((string name,DateTime dateTime,string note) in new[] { ("a day's row",new DateTime(2026,3,4),"Two surfaces."),("a row with a time, a line end and letters outside ASCII",new DateTime(2026,3,4,14,5,6),_arrayNotes[1].note) }) {
				List<OrthoChart> listOrthoCharts=new List<OrthoChart> { new OrthoChart { FieldName="Wire",FieldValue="018" },new OrthoChart { FieldName="Note",FieldValue=note } };
				Add("Ortho chart",name,new JsonObject { ["DateTimeService"]=dateTime.ToString("yyyy-MM-dd HH:mm:ss",CultureInfo.InvariantCulture),["Fields"]=new JsonArray(
					listOrthoCharts.Select(x => (JsonNode)new JsonObject { ["FieldName"]=x.FieldName,["FieldValue"]=x.FieldValue }).ToArray()) },SigMode.OrthoChart,
					OrthoCharts.GetKeyDataForSignatureHash(null,listOrthoCharts,dateTime),OrthoCharts.GetKeyDataForSignatureSaving(listOrthoCharts,dateTime),
					funcStore:(signatureBoxWrapper,keyData) => new FormOrthoChart.OrthoSignature { IsTopaz=signatureBoxWrapper.GetSigIsTopaz(),SigString=signatureBoxWrapper.GetSignature(keyData) }.ToString());
			}
		}

		private static readonly byte[] _arrayFileBytes=Encoding.ASCII.GetBytes("A made-up file.\r\n");

		///<summary>The images are in the patient's folder.</summary>
		private void AddDocuments() {
			bool isNullBefore=Prefs.DictIsNull();
			List<Pref> listPrefsBefore=isNullBefore ? new List<Pref>() : Enum.GetNames<PrefName>().Where(x => Prefs.GetContainsKey(x)).Select(x => Prefs.GetOne(x)).ToList();
			Prefs.FillCacheFromTable(OpenPmsDentalBusiness.Crud.PrefCrud.ListToTable(listPrefsBefore.Where(x => x.PrefName!=nameof(PrefName.AtoZfolderUsed))
				.Append(new Pref { PrefName=nameof(PrefName.AtoZfolderUsed),ValueString=((int)DataStorageType.LocalAtoZ).ToString(CultureInfo.InvariantCulture) }).ToList()));
			string folder=Path.Combine(Path.GetTempPath(),"signature-values-"+Guid.NewGuid().ToString("N"));
			Directory.CreateDirectory(folder);
			try {
				File.WriteAllBytes(Path.Combine(folder,"made-up.txt"),_arrayFileBytes);
				foreach((string name,string note) in _arrayNotes) {
					Document document=new Document { FileName="made-up.txt",Note=note };
					Add("Document",name,NewSigned(note),SigMode.Document,"",ImageStore.GetHashString(document,folder));
					Add("Document",name+", signed when the file was left out",NewSigned(note),SigMode.Document,"",ImageStore.GetHashString(document,folder,includeFileInHash:false));
				}
			}
			finally {
				Directory.Delete(folder,recursive:true);
				if(isNullBefore) {
					Prefs.ClearCache();
				}
				else {
					Prefs.FillCacheFromTable(OpenPmsDentalBusiness.Crud.PrefCrud.ListToTable(listPrefsBefore));
				}
			}
		}

		private void AddChartLetters() {
			Add("Chart letter","over its file",NewSigned(null),SigMode.Document,"",ChartLetters.GetSignatureKeyData(_arrayFileBytes));
			foreach((string name,string note) in _arrayNotes) {//made in another way, and opened too
				Add("Chart letter","over its file and note, "+name,NewSigned(note),SigMode.Document,"",ChartLetters.GetSignatureKeyDataCandidates(_arrayFileBytes,note)[1]);
			}
		}

		private static JsonObject NewSigned(string? note) {
			JsonObject jsonObject=new JsonObject { ["FileBase64"]=Convert.ToBase64String(_arrayFileBytes) };
			if(note!=null) {
				jsonObject["Note"]=note;
			}
			return jsonObject;
		}

		private void AddSheetsAndEForms() {
			foreach((string name,string note) in _arrayNotes) {
				List<SheetField> listSheetFields=new List<SheetField> { new SheetField { FieldType=SheetFieldType.Parameter,FieldValue="17" },new SheetField { FieldType=SheetFieldType.InputField,FieldValue=note },
					new SheetField { FieldType=SheetFieldType.CheckBox,FieldValue="" },new SheetField { FieldType=SheetFieldType.CheckBox,FieldValue="X" },
					new SheetField { FieldType=SheetFieldType.SigBox,FieldValue="0another" } };
				Add("Sheet",name,new JsonObject { ["Fields"]=new JsonArray(listSheetFields.Select(x => (JsonNode)new JsonObject { ["FieldType"]=x.FieldType.ToString(),["FieldValue"]=x.FieldValue }).ToArray()) },
					SigMode.Default,SigBox.GetSignatureKeySheets(listSheetFields),funcStore:(signatureBoxWrapper,keyData) => "0"+signatureBoxWrapper.GetSignature(keyData));//FormSheetFillEdit, for a box that is no pad's
				List<EFormField> listEFormFields=new List<EFormField> { new EFormField { FieldType=EnumEFormFieldType.TextField,ValueString=note },new EFormField { FieldType=EnumEFormFieldType.CheckBox,ValueString="X" },
					new EFormField { FieldType=EnumEFormFieldType.SigBox,ValueString="0another" } };
				Add("eForm",name,new JsonObject { ["Fields"]=new JsonArray(listEFormFields.Select(x => (JsonNode)new JsonObject { ["FieldType"]=x.FieldType.ToString(),["ValueString"]=x.ValueString }).ToArray()) },
					SigMode.Default,EForms.GetSignatureKeyData(listEFormFields),funcStore:(signatureBoxWrapper,keyData) => SignatureBoxSaves.GetEFormSignatureValue("",signatureBoxWrapper,keyData));
			}
		}
		#endregion Kinds

		///<summary>Signs as the kind's window does, looks what is in the stored signature without the program's box, and that the box finds it valid.</summary>
		private void Add(string kind,string name,JsonObject jsonObjectSigned,SigMode sigMode,string keyText,string keyHashText="",bool isElectronic=false,Func<SignatureBoxWrapper,string,string>? funcStore=null) {
			using SignatureBoxWrapper signatureBoxWrapper=new SignatureBoxWrapper { SignatureMode=sigMode };
			signatureBoxWrapper.ClearSignature();
			SignatureBox signatureBox=WindowRig.Get<SignatureBox>(signatureBoxWrapper,"signatureBox");
			if(isElectronic) {
				signatureBox.SetDigitalSig(ELECTRONIC);
			}
			else {
				signatureBox.SetPointList(_arrayPoints.ToList());
			}
			string keyData=keyHashText=="" ? keyText : keyHashText;
			string stored=funcStore==null ? signatureBoxWrapper.GetSignature(keyData) : funcStore(signatureBoxWrapper,keyData);
			string signature=stored.StartsWith("0:",StringComparison.Ordinal) ? stored.Substring(2) : kind=="Sheet" || kind=="eForm" ? stored.Substring(1) : stored;
			byte[] arrayKey=WindowRig.Get<byte[]>(signatureBox,"hash");
			using Aes aes=Aes.Create();
			aes.Key=arrayKey;
			string points=Encoding.UTF8.GetString(aes.DecryptCbc(Convert.FromBase64String(signature),new byte[16]));
			if(!isElectronic) {
				Assert.AreEqual(POINTS,points,kind+": "+name);
			}
			JsonObject jsonObject=new JsonObject { ["Kind"]=kind,["Case"]=name,["Signed"]=jsonObjectSigned };
			if(keyText!="") {
				jsonObject["KeyText"]=keyText;
			}
			if(keyHashText!="") {
				jsonObject["KeyHashText"]=keyHashText;
			}
			if(isElectronic) {
				jsonObject["ElectronicText"]=ELECTRONIC;
			}
			jsonObject["EncryptionKey"]=Convert.ToHexString(arrayKey).ToLowerInvariant();
			jsonObject["Points"]=points;
			jsonObject["Stored"]=stored;
			_jsonArray.Add(jsonObject);
			using SignatureBoxWrapper signatureBoxWrapperShown=new SignatureBoxWrapper { SignatureMode=sigMode };
			//These two kinds are hashed by the box when it shows them.
			signatureBoxWrapperShown.FillSignature(false,sigMode==SigMode.TreatPlan || sigMode==SigMode.OrthoChart ? keyText : keyData,signature);
			Assert.IsTrue(signatureBoxWrapperShown.IsValid && !signatureBoxWrapperShown.SigIsBlank,kind+": "+name);
		}
	}
}
