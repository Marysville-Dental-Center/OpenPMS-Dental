// MA-ROUTE-TP (docs/specs/api-treatment-plans.md, 3.6 and 5.4): Sign TP through the OpenPMS API against the fake one, which seals a signature as the service does
// (TreatPlansApiKit): a signature stored by the API is valid in the program's own box, one the program stored before stays valid, and one that is stored is never
// asked for again. No database exists in this suite. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Text.Json.Nodes;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.TreatPlansArea;
using OpenPmsDentalBusiness.UI;
using static OpenPmsApi.Tests.TreatPlansApiKit;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class TreatPlansSignTests {
		private const string POINTS="10,10;20,20;30,15";
		private static readonly DateTime _dateSignedBefore=new DateTime(2026,12,2,10,0,0);
		private TreatPlansApiKit _kit=null!;
		private readonly List<IDisposable> _listDisposables=new List<IDisposable>();

		[TestInitialize]
		public void TestInitialize() {
			_kit=new TreatPlansApiKit();
			_kit.ListRows=new List<ProcTP> { new ProcTP { Descript="Crown",PatAmt=1172.78 },new ProcTP { Descript="Filling",PatAmt=0.15 },new ProcTP { Descript="Credit",PatAmt=-0.001 } };
			_kit.ServeSign();
		}

		[TestCleanup]
		public void TestCleanup() {
			_listDisposables.ForEach(x => x.Dispose());
			_kit.Dispose();
		}

		#region Kit
		///<summary>Signed by the program itself, before the area was routed: its own box's encryption under its own key.</summary>
		private string SignedByTheProgram(TreatPlan treatPlan) {
			return SigBox.EncryptSigString(Encoding.UTF8.GetBytes(TreatPlans.GetKeyDataForSignatureSaving(treatPlan,_kit.ListRows)),POINTS);
		}

		private TreatPlan OpenPlan(string? namePatient=null) {
			return _kit.Open(TreatPlanStatus.Saved,treatPlan => {
				if(namePatient!=null) {
					treatPlan.SignatureText=namePatient;
					treatPlan.Signature=SignedByTheProgram(treatPlan);
					treatPlan.DateTSigned=_dateSignedBefore;
				}
			}).treatPlan;
		}

		///<summary>The window's box, changed as the user changes it: drawn in, signed electronically (the E button), or cleared. As FormTPsign gives it to the save.</summary>
		private TreatPlanSignBox Box(Action<SignatureBoxWrapper,SignatureBox>? action=null,string? typedName=null) {
			SignatureBoxWrapper signatureBoxWrapper=new SignatureBoxWrapper { SignatureMode=SignatureBoxWrapper.SigMode.TreatPlan,Width=331,Height=79 };
			_listDisposables.Add(signatureBoxWrapper);
			SignatureBox signatureBox=(SignatureBox)typeof(SignatureBoxWrapper).GetField("signatureBox",BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public)!
				.GetValue(signatureBoxWrapper)!;
			action?.Invoke(signatureBoxWrapper,signatureBox);
			return new TreatPlanSignBox { IsBoxChanged=action!=null,IsNameChanged=typedName!=null,TypedName=typedName??"",FuncGetSignature=signatureBoxWrapper.GetSignature,
				FuncGetIsTopaz=signatureBoxWrapper.GetSigIsTopaz,FuncIsReadable=() => signatureBoxWrapper.IsValid && !signatureBoxWrapper.SigIsBlank,
				FuncGetStrokes=() => {
					List<List<PointF>>? listStrokes=signatureBoxWrapper.GetStrokes(out SizeF sizeBox);
					return (listStrokes,sizeBox);
				} };
		}

		private TreatPlanSignBox Drawn(string? typedName=null) {
			return Box((x,signatureBox) => signatureBox.SetPointList(new List<PointF> { new PointF(20,20),new PointF(80,60),new PointF(0,0),new PointF(160,30),new PointF(0,0) }),typedName);
		}

		private TreatPlanSignAnswer Sign(TreatPlan treatPlan,TreatPlanSignBox? patient=null,TreatPlanSignBox? practice=null,Func<byte[]?>? funcMakePdf=null) {
			return TreatPlanSignCalls.Sign(treatPlan,_kit.ListRows,patient??Box(),practice??Box(),3,funcMakePdf??(() => null));
		}

		private void AssertValid(TreatPlan treatPlan,string signature) {
			Assert.IsTrue(IsValidInTheProgram(treatPlan,_kit.ListRows,signature));
		}
		#endregion Kit

		///<summary>The service's own golden key (crates/core/src/tpsig.rs, the_key_is_the_programs, itself from tests/GoldenOutputTests): the stand-in and the program make
		///the same one, so what is valid here is valid there.</summary>
		[TestMethod]
		public void TheKey_IsTheServicesAndThePrograms() {
			TreatPlan treatPlan=new TreatPlan { Note="Synthetic plan note",DateTP=new DateTime(2025,4,15),SignatureText="Ava Q Goldtest",SignaturePracticeText="Grace Goldsmith" };
			List<ProcTP> listRows=new List<ProcTP> { new ProcTP { Descript="Synthetic crown",PatAmt=617.28 },
				new ProcTP { Descript="Synthetic filling, three surfaces",PatAmt=0.15 },new ProcTP { Descript="Synthetic small charge",PatAmt=-0.001 } };
			const string keyData="Synthetic plan note20250415Ava Q GoldtestGrace GoldsmithSynthetic crown617.28Synthetic filling, three surfaces0.15Synthetic small charge0.00";
			const string keyHex="3F3F0D3F24503F3F3F093F3F6C193C4B";
			Assert.AreEqual(keyData,KeyData(treatPlan,listRows));
			Assert.AreEqual(keyData,TreatPlans.GetKeyDataForSignatureHash(treatPlan,listRows,CultureInfo.InvariantCulture));
			byte[] key=CipherKey(keyData);
			Assert.AreEqual(keyHex,Convert.ToHexString(key));
			Assert.AreEqual(keyHex,Convert.ToHexString(Encoding.UTF8.GetBytes(TreatPlans.GetHashStringForSignature(keyData))));
			Assert.AreEqual(SigBox.EncryptSigString(key,POINTS),Encrypt(key,POINTS),"The same encryption, character for character.");
		}

		[TestMethod]
		public void Patient_Draws_AndTheSignatureTheApiStored_IsValidInTheProgram() {
			TreatPlan treatPlan=OpenPlan();
			TreatPlanSignAnswer treatPlanSignAnswer=Sign(treatPlan,Drawn("Jane Sample"),funcMakePdf:() => Encoding.ASCII.GetBytes("%PDF-1.7 synthetic"));
			JsonObject body=_kit.GetBody();
			CollectionAssert.AreEquivalent(new[] { "Patient","ExpectedKeyText","ClinicNum","Pdf" },body.Select(x => x.Key).ToList(),"The practice's box was not touched.");
			ProceduresApiKit.AssertJson("[[[20,20],[80,60]],[[160,30]]]",body["Patient"]!["Strokes"]);
			Assert.AreEqual(3L,(long)body["ClinicNum"]!,"The clinic the user works in, whose sheet the window shows.");
			_kit.AssertRequests("GET /treatplans/61","POST /treatplans/61/Sign");
			TreatPlan treatPlanStored=_kit.GetStored();
			AssertValid(treatPlanStored,treatPlanStored.Signature);
			Assert.AreEqual("Jane Sample",treatPlanSignAnswer.TreatPlan.SignatureText);
			Assert.AreEqual(DateSignedNow,treatPlanSignAnswer.TreatPlan.DateTSigned);
			Assert.IsTrue(treatPlanSignAnswer.TreatPlan.DocNum>0);
			Assert.AreEqual(0,treatPlanSignAnswer.Problems.Count);
			Assert.AreEqual(1,_kit.CountMultiVisitsRefreshed,"Its source plan became the active one.");
			treatPlanStored.Note+=" Changed after signing.";
			Assert.IsFalse(IsValidInTheProgram(treatPlanStored,_kit.ListRows,treatPlanStored.Signature),"As before: a changed plan is not what was signed.");
		}

		///<summary>A plan signed before the area was routed: the practice signs too, and the patient's signature is as it was.</summary>
		[TestMethod]
		public void Practice_Signs_ThePatientsEarlierSignature_StaysAsItWasAndValid() {
			TreatPlan treatPlan=OpenPlan(namePatient:"Jane Sample");
			AssertValid(treatPlan,treatPlan.Signature);
			Sign(treatPlan,practice:Drawn());
			Assert.IsNull(_kit.GetBody()["Patient"]);
			TreatPlan treatPlanStored=_kit.GetStored();
			Assert.AreEqual(treatPlan.Signature,treatPlanStored.Signature);
			Assert.AreEqual(_dateSignedBefore,treatPlanStored.DateTSigned);
			AssertValid(treatPlanStored,treatPlanStored.Signature);
			AssertValid(treatPlanStored,treatPlanStored.SignaturePractice);
		}

		///<summary>A typed name changes the key of both signatures: the patient's follows it.</summary>
		[TestMethod]
		public void Practice_SignsWithATypedName_BothSignaturesAreValid() {
			TreatPlan treatPlan=OpenPlan(namePatient:"Jane Sample");
			Sign(treatPlan,practice:Drawn("Dr. Example"));
			TreatPlan treatPlanStored=_kit.GetStored();
			Assert.AreNotEqual(treatPlan.Signature,treatPlanStored.Signature);
			AssertValid(treatPlanStored,treatPlanStored.Signature);
			AssertValid(treatPlanStored,treatPlanStored.SignaturePractice);
			Assert.AreEqual(_dateSignedBefore,treatPlanStored.DateTSigned);
		}

		///<summary>What the program files no copy of (the practice files none, or the user said No to a copy whose file is gone), the API files none of either.</summary>
		[TestMethod]
		public void NoCopyWanted_NoneIsFiled_APdfThatCouldNotBeMade_IsTheApisToDraw() {
			TreatPlan treatPlan=OpenPlan();
			TreatPlanSignCalls.Sign(treatPlan,_kit.ListRows,Drawn(),Box(),3,funcMakePdf:null);
			Assert.IsTrue((bool)_kit.GetBody()["NoCopy"]!);
			Assert.IsFalse(_kit.GetBody().ContainsKey("Pdf"));
			Assert.AreEqual(0L,_kit.GetStored().DocNum);
			treatPlan=OpenPlan();
			Sign(treatPlan,Drawn(),funcMakePdf:() => null);
			Assert.IsFalse(_kit.GetBody().ContainsKey("NoCopy"));
			Assert.IsFalse(_kit.GetBody().ContainsKey("Pdf"));
			Assert.IsTrue(_kit.GetStored().DocNum>0);
		}

		///<summary>The box was signed the evening before, and the window saved the next morning: the time is the click's, as in the program.</summary>
		[TestMethod]
		public void ElectronicSignature_OfTheDayBefore_KeepsItsTime() {
			TreatPlan treatPlan=OpenPlan();
			TreatPlanSignBox treatPlanSignBox=Box((x,signatureBox) => signatureBox.SetDigitalSig("Digitally Signed by Example (UserNum:7)"));
			DateTime dateTimeClick=TreatPlansApiKit.DateSignedNow.AddHours(-15);
			treatPlanSignBox.FuncGetDateTimeDigital=() => dateTimeClick;
			Sign(treatPlan,treatPlanSignBox);
			Assert.AreEqual(dateTimeClick,DateTimeOffset.Parse((string)_kit.GetBody()["Patient"]!["DigitalAt"]!,CultureInfo.InvariantCulture).DateTime);
			AssertValid(_kit.GetStored(),_kit.GetStored().Signature);
		}

		[TestMethod]
		public void ElectronicSignature_IsWrittenByTheApi_WithTheTimeOfTheClick_AndValidInTheProgram() {
			TreatPlan treatPlan=OpenPlan();
			TreatPlanSignBox treatPlanSignBox=Box((x,signatureBox) => signatureBox.SetDigitalSig("Digitally Signed by Example (UserNum:7)"));
			DateTime dateTimeClick=new DateTime(2026,12,23,9,28,41);
			treatPlanSignBox.FuncGetDateTimeDigital=() => dateTimeClick;
			Sign(treatPlan,treatPlanSignBox);
			JsonObject patient=_kit.GetBody()["Patient"]!.AsObject();
			CollectionAssert.AreEquivalent(new[] { "Digital","DigitalAt" },patient.Select(x => x.Key).ToList());
			Assert.AreEqual(dateTimeClick,DateTimeOffset.Parse((string)patient["DigitalAt"]!,CultureInfo.InvariantCulture).DateTime);
			AssertValid(_kit.GetStored(),_kit.GetStored().Signature);
		}

		///<summary>A pad encrypts with the characters the program gives it: they go along, so that the API can tell whether they are this plan's.</summary>
		[TestMethod]
		public void SignaturePad_ItsTextAndItsKeyGoAlong() {
			TreatPlan treatPlan=OpenPlan();
			string keyTextPad="";
			TreatPlanSignBox treatPlanSignBox=new TreatPlanSignBox { IsBoxChanged=true,IsNameChanged=true,TypedName="Jane Sample",FuncGetIsTopaz=() => true,FuncGetSignature=x => {
				keyTextPad=x;
				return "0A1B2C";
			} };
			Sign(treatPlan,treatPlanSignBox);
			TreatPlan treatPlanStored=_kit.GetStored();
			Assert.AreEqual("0A1B2C",treatPlanStored.Signature);
			Assert.IsTrue(treatPlanStored.SigIsTopaz);
			Assert.AreEqual(TreatPlans.GetKeyDataForSignatureSaving(treatPlanStored,_kit.ListRows),keyTextPad,"The key a window checks the pad's signature with later.");
		}

		///<summary>The API cannot open a pad's signature: the program makes a stored one again under the new name's key, the other box's too, and it is no new signature.
		///</summary>
		[TestMethod]
		public void SignaturePad_StoredBefore_FollowsAChangedName_AndKeepsItsDate() {
			TreatPlan treatPlan=_kit.Open(TreatPlanStatus.Saved,x => {
				x.Signature="AA11";
				x.SigIsTopaz=true;
				x.DateTSigned=_dateSignedBefore;
			}).treatPlan;
			string keyTextPad="";
			TreatPlanSignBox treatPlanSignBoxPatient=new TreatPlanSignBox { FuncGetIsTopaz=() => true,FuncIsReadable=() => true,FuncGetSignature=x => {
				keyTextPad=x;
				return "BB22";
			} };
			Sign(treatPlan,treatPlanSignBoxPatient,Drawn("Dr. Example"));
			JsonObject patient=_kit.GetBody()["Patient"]!.AsObject();
			CollectionAssert.AreEqual(new[] { "Topaz" },patient.Select(x => x.Key).ToList());
			Assert.IsTrue((bool)patient["Topaz"]!["StoredAgain"]!);
			TreatPlan treatPlanStored=_kit.GetStored();
			Assert.AreEqual("BB22",treatPlanStored.Signature);
			Assert.AreEqual(_dateSignedBefore,treatPlanStored.DateTSigned);
			Assert.AreEqual(TreatPlans.GetKeyDataForSignatureSaving(treatPlanStored,_kit.ListRows),keyTextPad);
			Assert.AreEqual(0,_kit.CountMultiVisitsRefreshed,"The patient chose nothing now.");
			//The same key: nothing to make again.
			keyTextPad="";
			Sign(_kit.GetStored(),treatPlanSignBoxPatient,Drawn());
			Assert.IsNull(_kit.GetBody()["Patient"]);
			Assert.AreEqual("",keyTextPad);
		}

		///<summary>Change User: each box's person in a header of their own, with what they sign and nothing else; signed out with the window.</summary>
		[TestMethod]
		public void ChangeUser_EachBoxsSigner_GoesInTheHeaderAlone() {
			TreatPlan treatPlan=OpenPlan();
			using ApiSigners apiSigners=new ApiSigners();
			apiSigners.Change(1,8,isDomainAuthenticated:true);
			apiSigners.Change(2,9,isDomainAuthenticated:false);
			TreatPlanSignBox treatPlanSignBoxPatient=Drawn();
			treatPlanSignBoxPatient.IsSignerChanged=true;
			treatPlanSignBoxPatient.Signer=apiSigners.Get(1);
			treatPlanSignBoxPatient.IsSignerByDomain=true;
			TreatPlanSignBox treatPlanSignBoxPractice=Box();
			treatPlanSignBoxPractice.IsSignerChanged=true;
			treatPlanSignBoxPractice.Signer=apiSigners.Get(2);
			_kit.TakeRequests();
			Sign(treatPlan,treatPlanSignBoxPatient,treatPlanSignBoxPractice);
			(string signer,string signer2)=_kit.ListSignersSeen[0];
			StringAssert.StartsWith(signer,"Bearer ");
			Assert.AreEqual("",signer2,"Nothing was done in the practice's box.");
			Assert.IsTrue((bool)_kit.GetBody()["Patient"]!["SignerByDomain"]!);
			string token=signer.Substring("Bearer ".Length);
			RecordedRequest recordedRequest=_kit.Server.GetRequests().Last();
			Assert.AreNotEqual(signer,recordedRequest.GetHeader("Authorization"),"The signed-in user saves it.");
			Assert.IsFalse((recordedRequest.PathAndQuery+recordedRequest.Body).Contains(token));
			Assert.AreEqual("",_kit.Server.GetRequests()[0].GetHeader("Openpms-Signer"),"Not with the read.");
			//Both at once.
			treatPlanSignBoxPractice=Drawn();
			treatPlanSignBoxPractice.IsSignerChanged=true;
			treatPlanSignBoxPractice.Signer=apiSigners.Get(2);
			Sign(_kit.GetStored(),treatPlanSignBoxPatient,treatPlanSignBoxPractice);
			Assert.AreEqual(signer,_kit.ListSignersSeen[1].signer);
			StringAssert.StartsWith(_kit.ListSignersSeen[1].signer2,"Bearer ");
			Assert.AreNotEqual(signer,_kit.ListSignersSeen[1].signer2);
			Assert.IsNull(_kit.GetBody()["Practice"]!["SignerByDomain"]);
			Assert.IsFalse(_kit.ListLog.Any(x => x.Contains(token,StringComparison.Ordinal) || x.Contains("Bearer",StringComparison.Ordinal)));
			apiSigners.Dispose();
			Assert.AreEqual(2,_kit.Server.CountSignOuts);
		}

		///<summary>Change User to the signed-in user: the log line still says that the user was changed, as the program's does.</summary>
		[TestMethod]
		public void ChangeUser_ToTheSignedInUser_IsTheirOwnSession() {
			TreatPlanSignBox treatPlanSignBox=Drawn();
			treatPlanSignBox.IsSignerChanged=true;
			Sign(OpenPlan(),treatPlanSignBox);
			RecordedRequest recordedRequest=_kit.Server.GetRequests().Last();
			Assert.AreEqual(recordedRequest.GetHeader("Authorization"),recordedRequest.GetHeader("Openpms-Signer"));
		}

		[TestMethod]
		public void Cleared_IsCleared_WithItsDate() {
			TreatPlan treatPlan=OpenPlan(namePatient:"");
			Sign(treatPlan,Box((signatureBoxWrapper,signatureBox) => signatureBoxWrapper.ClearSignature()));
			ProceduresApiKit.AssertJson("{'Clear':true}",_kit.GetBody()["Patient"]);
			Assert.AreEqual("",_kit.GetStored().Signature);
			Assert.AreEqual(DateTime.MinValue,_kit.GetStored().DateTSigned);
		}

		#region Not the plan the window read
		[TestMethod]
		public void ARowChangedElsewhere_IsRefused_NothingIsStored() {
			TreatPlan treatPlan=OpenPlan();
			List<ProcTP> listRowsWindow=_kit.ListRows;
			_kit.ListRows=listRowsWindow.Select(x => x.Copy()).ToList();
			_kit.ListRows[0].PatAmt=900;
			ApiException ex=Assert.ThrowsExactly<ApiException>(() => TreatPlanSignCalls.Sign(treatPlan,listRowsWindow,Drawn(),Box(),0,() => null));
			StringAssert.StartsWith(TreatPlanCalls.GetUserText(ex),"This treatment plan was changed by someone else while it was open here, so it was not signed.");
			Assert.AreEqual("",_kit.GetStored().Signature);
		}

		[TestMethod]
		public void SignedOnATabletMeanwhile_IsToldInTheProgramsWords_AndNothingIsOverwritten() {
			TreatPlan treatPlan=OpenPlan();
			_kit.Change("Signature","c2lnbmVk");
			ApiException ex=Assert.ThrowsExactly<ApiException>(() => Sign(treatPlan,Drawn()));
			StringAssert.StartsWith(TreatPlanCalls.GetUserText(ex),"This treatment plan was signed, or its signature was cleared, while it was open here");
			_kit.AssertRequests("GET /treatplans/61");
			_kit.Change("Signature","");
			_kit.Api.ActionBeforeWrite=() => _kit.Change("Signature","c2lnbmVk");//between the read and the save
			Assert.Throws<ApiPreconditionFailedException>(() => Sign(treatPlan,Drawn()));
			Assert.AreEqual("c2lnbmVk",_kit.GetStored().Signature);
		}
		#endregion Not the plan the window read

		#region Stored once
		///<summary>200 with ChoiceProblem: the signature is stored, so it is one request, and the texts are for staff.</summary>
		[TestMethod]
		public void AChoiceNotCompleted_IsTold_TheSignatureStands() {
			TreatPlan treatPlan=OpenPlan();
			_kit.ChoiceProblem="The plan is signed, but the plan it was saved from was not made active. Make that plan active in its edit window.";
			_kit.ArchiveProblem="No copy was stored.";
			TreatPlanSignAnswer treatPlanSignAnswer=Sign(treatPlan,Drawn());
			CollectionAssert.AreEqual(new[] { _kit.ArchiveProblem,_kit.ChoiceProblem },treatPlanSignAnswer.Problems.ToList());
			_kit.AssertRequests("GET /treatplans/61","POST /treatplans/61/Sign");
			AssertValid(_kit.GetStored(),_kit.GetStored().Signature);
		}

		///<summary>The answer is lost: Save again sends the same request with its key, though a PDF made again would differ, and does not find the plan signed by another.
		///</summary>
		[TestMethod]
		public void AnswerLost_SaveAgain_IsTheSameSignature() {
			TreatPlan treatPlan=OpenPlan();
			TreatPlanSignBox treatPlanSignBox=Drawn();
			int countPdfs=0;
			Func<byte[]?> funcMakePdf=() => Encoding.ASCII.GetBytes("%PDF-1.7 "+(++countPdfs));
			_kit.Api.CountAnswersToLose=10;
			Assert.AreEqual(0,Assert.Throws<ApiException>(() => Sign(treatPlan,treatPlanSignBox,funcMakePdf:funcMakePdf)).Status);
			_kit.Api.CountAnswersToLose=0;
			TreatPlanSignAnswer treatPlanSignAnswer=Sign(treatPlan,treatPlanSignBox,funcMakePdf:funcMakePdf);
			Assert.AreEqual(1,countPdfs);
			Assert.AreEqual(1,_kit.Server.GetRequests().Where(x => x.Method=="POST").Select(x => x.GetHeader("Idempotency-Key")+x.Body).Distinct().Count());
			Assert.AreEqual(_kit.GetStored().Signature,treatPlanSignAnswer.TreatPlan.Signature);
		}

		///<summary>A PDF that is too large for the request goes first, by itself; the signature names it.</summary>
		[TestMethod]
		public void ALargePdf_IsGivenFirst_AndThePlanIsSignedWithIt() {
			TreatPlan treatPlan=OpenPlan();
			JsonObject? document=null;
			_kit.Api.Serve(ApiOperations.UploadDocumentFile,call => {
				document=call.Body;
				return new JsonObject { ["PatNum"]=call.Body["PatNum"]!.DeepClone(),["Folder"]="",["FileName"]="copy.pdf",["Path"]="copy.pdf",["FileKey"]=call.Body["FileKey"]!.DeepClone(),
					["Size"]=TreatPlanSignCalls.PDF_BYTES_MAX+1,["Sha256"]=call.Body["Sha256"]!.DeepClone() };
			});
			Sign(treatPlan,Drawn(),funcMakePdf:() => new byte[TreatPlanSignCalls.PDF_BYTES_MAX+1]);
			Assert.AreEqual(treatPlan.PatNum+" .pdf TreatPlanCopy",document!["PatNum"]+" "+document["Extension"]+" "+document["Purpose"]);
			JsonObject body=_kit.GetBody();
			Assert.IsFalse(body.ContainsKey("Pdf"));
			Assert.AreEqual((string)document["FileKey"]!,(string)body["PdfFileKey"]!);
			Assert.AreNotEqual("",_kit.GetStored().Signature);
		}

		///<summary>The copy was refused: nothing was signed, and the refusal is shown. Save can be pressed again.</summary>
		[TestMethod]
		public void ALargePdf_ThatIsRefused_SignsNothing() {
			TreatPlan treatPlan=OpenPlan();
			_kit.Api.Serve(ApiOperations.UploadDocumentFile,call => throw new FakeSetupListsApi.Refusal(422,"file_too_large","The file is too large"));
			Assert.AreEqual("file_too_large",Assert.Throws<ApiException>(() => Sign(treatPlan,Drawn(),funcMakePdf:() => new byte[TreatPlanSignCalls.PDF_BYTES_MAX+1])).Code);
			Assert.AreEqual("",_kit.GetStored().Signature);
		}

		///<summary>Nothing signed, only the missing copy filed again.</summary>
		[TestMethod]
		public void OnlyTheCopy_ChangesNoSignature() {
			TreatPlan treatPlan=OpenPlan(namePatient:"Jane Sample");
			Sign(treatPlan,funcMakePdf:() => Encoding.ASCII.GetBytes("%PDF-1.7"));
			ProceduresApiKit.AssertJson("{}",_kit.GetBody()["Patient"]);
			Assert.AreEqual(treatPlan.Signature,_kit.GetStored().Signature);
			Assert.AreEqual(0,_kit.CountMultiVisitsRefreshed);
		}
		#endregion Stored once

		///<summary>A computer that writes a decimal comma: the signatures it made before, and those of the API, are both valid on it.</summary>
		[TestMethod]
		public void DecimalComma_TheComputersOwnAndTheApisSignatures_AreValid() {
			CultureInfo cultureInfoOld=CultureInfo.CurrentCulture;
			CultureInfo.CurrentCulture=CultureInfo.GetCultureInfo("de-DE");
			try {
				TreatPlan treatPlan=OpenPlan(namePatient:"Jane Sample");
				AssertValid(treatPlan,treatPlan.Signature);
				Sign(treatPlan,practice:Drawn());
				AssertValid(_kit.GetStored(),_kit.GetStored().SignaturePractice);
				AssertValid(_kit.GetStored(),_kit.GetStored().Signature);
			}
			finally {
				CultureInfo.CurrentCulture=cultureInfoOld;
			}
		}
	}
}
