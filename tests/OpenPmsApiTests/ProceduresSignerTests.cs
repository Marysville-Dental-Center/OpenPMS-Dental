// Change User of a signature box through the OpenPMS API (docs/specs/api-procedures.md, 7.1): the other person's session goes with what they sign and with nothing
// else, is in no log or message, and ends with the window, however it closes; and what a signature box saves beside it: an emptied one, a device's on a locked note,
// the two of a group note, the lock. No database exists in this suite. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Procs;
using B=OpenPmsDentalBusiness;
using static OpenPmsApi.Tests.ProceduresApiKit;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class ProceduresSignerTests {
		private ProceduresApiKit _kit=null!;
		private ApiSigners _apiSigners=null!;

		[TestInitialize]
		public void TestInitialize() {
			_kit=new ProceduresApiKit();
			_apiSigners=new ApiSigners();
			B.ProcedureCodes.FillCacheFromTable(B.Crud.ProcedureCodeCrud.ListToTable(new List<B.ProcedureCode> { new B.ProcedureCode { CodeNum=31,ProcCode="Z0001" } },"ProcedureCode"));
		}

		[TestCleanup]
		public void TestCleanup() {
			B.ProcedureCodes.ClearCache();
			_apiSigners.Dispose();
			_kit.Dispose();
		}

		private static ProcNoteSignature MakeSignature() {
			return new ProcNoteSignature { BoxWidth=362,BoxHeight=79,Strokes=new List<List<List<decimal>>> { new List<List<decimal>> { new List<decimal> { 1,2 } } } };
		}

		///<summary>User 8 signs in in a box; returns their access token, as a call of theirs (which nothing serves here) sends it.</summary>
		private string ChangeUser(long userNum=8,int box=1) {
			_apiSigners.Change(box,userNum,isDomainAuthenticated:false);
			ApiCall apiCall=new ApiCall(ApiOperations.SetProceduresCpoe) { Body=new JsonObject { ["ProcNums"]=new JsonArray(41) } };
			ApiSigner.Put(apiCall,_apiSigners.Get(box));
			Assert.ThrowsExactly<ApiException>(() => ProcedureCalls.Send<JsonObject>(apiCall));
			string token=_kit.Server.GetRequests().Last(x => x.PathAndQuery.EndsWith("/Cpoe")).GetHeader("Openpms-Signer");
			StringAssert.StartsWith(token,"Bearer ");
			return token.Substring("Bearer ".Length);
		}

		private List<string> GetSignerHeaders(string name="Openpms-Signer") {
			return _kit.Server.GetRequests().Where(x => !x.PathAndQuery.Contains("/auth/")).Select(x => x.GetHeader(name)).ToList();
		}

		#region The session
		[TestMethod]
		public void ChangeUser_OpensASessionOfThatPerson_WhichEndsWithTheWindow() {
			string token=ChangeUser();
			RecordedRequest recordedRequest=_kit.Server.GetRequests()[0];
			JsonObject jsonObject=Without(JsonNode.Parse(recordedRequest.Body)!.AsObject(),"SessionName");
			Assert.AreEqual(OpenPmsDentalBusiness.Security.GetComplexComputerName(),(string?)jsonObject["LogComputerName"],"The Audit Trail names the computer for them too.");
			Assert.IsTrue(jsonObject["LogFormat"]!.AsObject().Count>0,"As this computer writes dates and amounts, for them too.");
			Assert.AreEqual(ApiSession.GetClientVersion(),(string?)jsonObject["ClientVersion"],"What the API leaves to this program goes by it, in their session too.");
			AssertJson("{'AuthMethod':'Password','LogSource':'None','Method':'Client','UserNum':8}",
				Without(Without(Without(Without(jsonObject,"LogComputerName"),"LogCulture"),"LogFormat"),"ClientVersion"));
			Assert.AreEqual(8,_apiSigners.Get()!.UserNum);
			Assert.IsNull(_apiSigners.Get(2),"The other box is still the signed-in user's.");
			_apiSigners.Dispose();
			Assert.AreEqual(1,_kit.Server.CountSignOuts);
			Assert.AreEqual("Bearer "+token,_kit.Server.GetRequests().Last().GetHeader("Authorization"),"It is their session that ends, not the program's.");
			Assert.IsNull(_apiSigners.Get());
			_apiSigners.Dispose();
			Assert.AreEqual(1,_kit.Server.CountSignOuts,"Once.");
			//The program's own session goes on.
			_kit.Store(MakeProcedure(41));
			ProcedureCalls.Send<JsonObject>(new ApiCall(ApiOperations.GetProcedure) { PathValues=ProcedureCalls.Path("ProcNum",41) });
		}

		private static JsonObject Without(JsonObject jsonObject,string name) {
			jsonObject.Remove(name);
			return jsonObject;
		}

		///<summary>A form leaves its synchronization context on its thread, on which nothing pumps messages here: never on the test's own, which would then wait forever.
		///</summary>
		private static void OnThreadOfAWindow(Action action) {
			B.Userod userod=B.Security.CurUser;
			Exception? exception=null;
			System.Threading.Thread thread=new System.Threading.Thread(() => {
				try {
					B.Security.CurUser=userod;
					action();
				}
				catch(Exception ex) {
					exception=ex;
				}
			});
			thread.SetApartmentState(System.Threading.ApartmentState.STA);
			thread.Start();
			Assert.IsTrue(thread.Join(TimeSpan.FromSeconds(60)),"It waits for something.");
			Assert.IsNull(exception,exception?.ToString());
		}

		///<summary>Windows are closed by an exception too: a using disposes them.</summary>
		[TestMethod]
		public void Window_ClosedOrDisposedByAnException_SignsThemOut() {
			OnThreadOfAWindow(() => {
				try {
					using System.Windows.Forms.Form form=new System.Windows.Forms.Form();
					ApiSigners apiSigners=OpenPmsDental.SignerL.Open(form);
					Assert.IsTrue(OpenPmsDental.SignerL.TryChange(form,apiSigners,1,B.Security.CurUser,new B.Userod { UserNum=8 },isDomainAuthenticated:false));
					Assert.AreEqual(8,apiSigners.Get()!.UserNum);
					Assert.AreEqual(0,_kit.Server.CountSignOuts);
					throw new InvalidOperationException("Synthetic.");
				}
				catch(InvalidOperationException) {
					return;
				}
			});
			Assert.AreEqual(1,_kit.Server.CountSignOuts);
		}

		[TestMethod]
		public void ChangeUser_Refused_KeepsWhoTheBoxHad() {
			ChangeUser();
			_kit.Server.RefuseSessionsCode="service_account";
			Assert.ThrowsExactly<ApiForbiddenException>(() => _apiSigners.Change(1,9,isDomainAuthenticated:false));
			Assert.AreEqual(8,_apiSigners.Get()!.UserNum);
			//Back to the signed-in user: nobody signs in.
			_kit.TakeRequests();
			_apiSigners.Change(1,7,isDomainAuthenticated:false);
			Assert.IsNull(_apiSigners.Get());
			_kit.AssertRequests();
		}

		[TestMethod]
		public void AreaOff_ChangeUser_AsksTheApiNothing() {
			ApiRouting.FuncIsRoutedOverride=null;
			OnThreadOfAWindow(() => {
				using System.Windows.Forms.Form form=new System.Windows.Forms.Form();
				Assert.IsTrue(OpenPmsDental.SignerL.TryChange(form,_apiSigners,1,B.Security.CurUser,new B.Userod { UserNum=8 },isDomainAuthenticated:true,
					ApiSignerPlace.ProcedureNote,5,41));
			});
			Assert.IsNull(_apiSigners.Get());
			_kit.AssertRequests();
		}

		[TestMethod]
		public void DomainSignIn_IsLoggedByTheApi_AtOnce_OrWhenTheProcedureIsStored() {
			_kit.Api.Serve(ApiOperations.LogSignerChange,call => null);
			_apiSigners.Change(1,8,isDomainAuthenticated:true,ApiSignerPlace.ProcedureNote,5,41,7);
			AssertJson("{'FromUserNum':7,'PatNum':5,'Place':'ProcedureNote','ProcNum':41}",_kit.GetBody());
			_kit.AssertRequests("POST /auth/sessions","POST /securitylogs/LogSignerChange");
			//The program writes no entry for a password of its own.
			_apiSigners.Change(1,9,isDomainAuthenticated:false,ApiSignerPlace.ProcedureNote,5,41,8);
			_kit.AssertRequests("POST /auth/sessions");
			//A new group note is not stored yet.
			_apiSigners.Change(2,8,isDomainAuthenticated:true,ApiSignerPlace.GroupNoteSignature2,5,ProcedureSaves.PROCNUM_UNSAVED,7);
			_kit.AssertRequests("POST /auth/sessions");
			_apiSigners.LogWaiting(51);
			AssertJson("{'FromUserNum':7,'PatNum':5,'Place':'GroupNoteSignature2','ProcNum':51}",_kit.GetBody());
			Assert.AreNotEqual("",GetSignerHeaders().Single());
			_kit.AssertRequests("POST /securitylogs/LogSignerChange");
			_apiSigners.LogWaiting(51);
			_kit.AssertRequests();
			//Back to the signed-in user after a domain sign-in: their own session says who signs now.
			_apiSigners.Change(2,7,isDomainAuthenticated:true,ApiSignerPlace.GroupNoteSignature2,5,51,8);
			Assert.AreEqual(_kit.Server.GetRequests().Single().GetHeader("Authorization"),GetSignerHeaders().Single());
			Assert.IsNull(_apiSigners.Get(2));
			//Not logged: not changed either.
			_kit.Api.RefusalNext=Refused(404,"not_found","No such procedure.");
			Assert.ThrowsExactly<ApiException>(() => _apiSigners.Change(2,8,isDomainAuthenticated:true,ApiSignerPlace.GroupNoteSignature2,5,51,7));
			Assert.IsNull(_apiSigners.Get(2));
		}

		[TestMethod]
		public void OperationsThatTakeNoSigner_AreNeverSentOne() {
			CollectionAssert.AreEquivalent(new[] { "saveProcedure","createProcedures","saveProcedureNote","signProcedureNotes","setProceduresCpoe","getProcedureNoteSignatureKey",
				"logSignerChange","createProcedureGroupNote","updateProcedureGroupNote","signTreatPlan","setOrthoChartLock","saveOrthoChart","startOrthoChartDay","saveSheet" },ApiOperations.All.Where(x => x.Signers>0).Select(x => x.OperationId).ToArray());
			ChangeUser();
			_kit.TakeRequests();
			ApiCall apiCall=new ApiCall(ApiOperations.GetProcedure) { PathValues=ProcedureCalls.Path("ProcNum",41) };
			ApiSigner.Put(apiCall,_apiSigners.Get());
			Assert.ThrowsExactly<ArgumentException>(() => ProcedureCalls.Send<JsonObject>(apiCall));
			apiCall=new ApiCall(ApiOperations.SetProceduresCpoe) { Body=new JsonObject { ["ProcNums"]=new JsonArray(41) } };
			ApiSigner.Put(apiCall,null,_apiSigners.Get());
			Assert.ThrowsExactly<ArgumentException>(() => ProcedureCalls.Send<JsonObject>(apiCall),"It takes one.");
			_kit.AssertRequests();
		}
		#endregion The session

		#region A quick charge of several, of different persons
		private static ProcedureSave MakeCharge(string billingNote,ApiSigner? apiSigner) {
			B.Procedure procedure=MakeProcedure(ProcedureSaves.PROCNUM_UNSAVED,x => { x.ProcStatus=B.ProcStat.C; x.BillingNote=billingNote; });
			return new ProcedureSave(procedure,procedure.Copy()) { IsQuickAdd=true,Note="Seen.",Signature=MakeSignature(),Signer=apiSigner };
		}

		///<summary>Whoever signs, it is one request and so one line in the Audit Trail: every entry says whose it is, and the header has the persons the entries name, each once.</summary>
		[TestMethod]
		public void QuickCharge_OfDifferentPersons_IsOneRequest_ThatNamesEachEntrysOwn() {
			string token8=ChangeUser(8);
			ApiSigner apiSigner8=_apiSigners.Get()!;
			string token9=ChangeUser(9);
			ApiSigner apiSigner9=_apiSigners.Get()!;
			string token8Again=ChangeUser(8);//in another window
			ApiSigner apiSigner8Again=_apiSigners.Get()!;
			_kit.TakeRequests();
			_kit.ServeCreate(call => {
				JsonArray jsonArray=call.Body["Entries"]!.AsArray();
				int entry=jsonArray.Select((x,i) => (string?)x!["BillingNote"]=="C" ? i : -1).Max();
				if(entry>=0) {
					throw Refused(409,"future_date","Completed procedures cannot be set for future dates.",entry);
				}
			});
			ProceduresEntered proceduresEntered=ProcedureSaves.CreateQuickCharges(new List<ProcedureSave> { MakeCharge("A",apiSigner8),MakeCharge("B",null),MakeCharge("C",apiSigner9),
				MakeCharge("D",apiSigner8Again) },(x,procedure) => null);
			CollectionAssert.AreEqual(new[] { "A","B","D" },proceduresEntered.Entered.Select(x => x.BillingNote).ToArray());
			List<JsonObject> listBodies=_kit.GetBodies();
			CollectionAssert.AreEqual(new[] { "8 7 9 8","8 7 8" },listBodies.Select(x => string.Join(" ",x["EditedEntries"]!.AsArray().Select(y => (long)y!["SignerUserNum"]!))).ToArray());
			CollectionAssert.AreEqual(new[] { "Bearer "+token8Again+", Bearer "+token9,"Bearer "+token8Again },GetSignerHeaders(),"Nobody whom no entry names.");
			Assert.AreNotEqual(token8,token8Again);
			_kit.AssertRequests("POST /procedurelogs/Batch","POST /procedurelogs/Batch");
			//Without another person nothing is said of it.
			_kit.ServeCreate();
			ProcedureSaves.CreateQuickCharges(new List<ProcedureSave> { MakeCharge("A",null),MakeCharge("B",null) },(x,procedure) => null);
			Assert.IsTrue(_kit.GetBody()["EditedEntries"]!.AsArray().All(x => !x!.AsObject().ContainsKey("SignerUserNum")));
			Assert.AreEqual("",GetSignerHeaders().Single());
		}

		[TestMethod]
		public void QuickCharge_OfMorePersonsThanOneRequestTakes_TheOthersGoAlone() {
			_kit.ServeCreate();
			List<ProcedureSave> listProcedureSaves=new List<ProcedureSave>();
			for(int i=0;i<ApiSigner.MAX_SEVERAL+1;i++) {
				_apiSigners.Change(1,20+i,isDomainAuthenticated:false);
				listProcedureSaves.Add(MakeCharge("Of "+(20+i),_apiSigners.Get()));
			}
			_kit.TakeRequests();
			Assert.AreEqual(ApiSigner.MAX_SEVERAL+1,ProcedureSaves.CreateQuickCharges(listProcedureSaves,(x,procedure) => null).Entered.Count);
			CollectionAssert.AreEquivalent(new[] { 1,ApiSigner.MAX_SEVERAL },_kit.GetBodies().Select(x => x["Entries"]!.AsArray().Count).ToArray());
			CollectionAssert.AreEquivalent(new[] { 1,ApiSigner.MAX_SEVERAL },GetSignerHeaders().Select(x => x.Split(',').Length).ToArray());
			_kit.AssertRequests("POST /procedurelogs/Batch","POST /procedurelogs/Batch");
		}

		///<summary>One goes alone, and the others get no answer, or Cancel at the question whether they are the same ones as before: the one that is entered shows.</summary>
		[TestMethod]
		public void QuickCharge_OneAloneIsEntered_AndShows_WhateverBecomesOfTheOthers() {
			_kit.ServeCreate();
			List<ProcedureSave> listProcedureSaves=new List<ProcedureSave>();
			for(int i=0;i<ApiSigner.MAX_SEVERAL+1;i++) {
				_apiSigners.Change(1,20+i,isDomainAuthenticated:false);
				listProcedureSaves.Add(MakeCharge("Of "+(20+i),_apiSigners.Get()));
			}
			List<ProcedureSave> MakeAgain() => listProcedureSaves.ConvertAll(x => MakeCharge(x.Procedure.BillingNote,x.Signer));
			_kit.Api.ActionBeforeWrite=() => _kit.Api.ActionBeforeWrite=() => _kit.Api.CountAnswersToLose=10;//from the second request on
			ProceduresEntered proceduresEntered=ProcedureSaves.CreateQuickCharges(MakeAgain(),(x,procedure) => null);
			_kit.Api.CountAnswersToLose=0;
			Assert.AreEqual(1,proceduresEntered.Entered.Count);
			Assert.AreEqual(ApiSigner.MAX_SEVERAL,proceduresEntered.Refused.Count);
			List<string> listAsked=new List<string>();
			proceduresEntered=ProcedureSaves.CreateQuickCharges(MakeAgain(),(x,procedure) => {
				listAsked.Add(x.Code);
				return null;
			});
			Assert.AreEqual("entered_again",string.Join(",",listAsked));
			Assert.AreEqual(1,proceduresEntered.Entered.Count);
			Assert.AreEqual(0,proceduresEntered.Refused.Count);
		}

		///<summary>The window of a quick charge closes before its procedure is stored: its people stay signed in until then, and a change after a domain sign-in is logged with
		///the number the procedure gets.</summary>
		[TestMethod]
		public void HandedOver_TheySignAndAreLoggedAfterTheWindowClosed() {
			_kit.Api.Serve(ApiOperations.LogSignerChange,call => null);
			_apiSigners.Change(1,8,isDomainAuthenticated:true,ApiSignerPlace.ProcedureNote,5,ProcedureSaves.PROCNUM_UNSAVED,7);
			ApiSigner apiSigner=_apiSigners.Get()!;
			using(ApiSigners apiSigners=_apiSigners.HandOver()) {
				_apiSigners.Dispose();
				Assert.AreEqual(0,_kit.Server.CountSignOuts);
				_kit.ServeCreate();
				ProcedureSave procedureSave=MakeCharge("A",apiSigner);
				ProcedureSaves.CreateQuickCharges(new List<ProcedureSave> { procedureSave,MakeCharge("B",null) },(x,procedure) => null);
				apiSigners.LogWaiting(procedureSave.Procedure.ProcNum);
				Assert.AreEqual(procedureSave.Procedure.ProcNum,(long)_kit.GetBody()["ProcNum"]!);
			}
			Assert.AreEqual(1,_kit.Server.CountSignOuts);
			string source=ApiAreaTests.ReadSource("OpenPmsDental","Forms","FormProcEdit.Routed.cs");
			StringAssert.Contains(source,"if(ActionCollect!=null && IsUnsaved) {");
			StringAssert.Contains(source,"procedureSave.Signers=apiSigners;");
			StringAssert.Contains(ApiAreaTests.ReadSource("OpenPmsDental","Main Modules","ControlAccount.QuickCharge.cs"),"listProcedureSaves.ForEach(x => x.Signers?.Dispose());");
		}

		///<summary>A pad's or digital signature is made in the window, with the key its note will have, and goes with its entry: one save, one line, and the lock with it.</summary>
		[TestMethod]
		public void QuickCharge_SignedOnAPad_GoesWithTheOthers_InTheOneSave() {
			ChangeUser(8);
			_kit.TakeRequests();
			_kit.ServeCreate();
			ProcedureSave MakeSigned(string billingNote,string note,ApiSigner? apiSigner,bool isLocked) {
				ProcedureSave procedureSave=MakeCharge(billingNote,apiSigner);
				procedureSave.Procedure.IsLocked=isLocked;
				procedureSave.Signature=null;
				procedureSave.Note=note;
				procedureSave.SignatureMade=new ProcNoteSignatureMade(ProcedureNotesApi.GetKeyTextToStore(note,apiSigner?.UserNum??7),"sealed "+billingNote,isTopaz:billingNote=="A");
				return procedureSave;
			}
			List<ProcedureSave> listProcedureSaves=new List<ProcedureSave> { MakeSigned("A","Seen.\r\nTwice.",_apiSigners.Get(),isLocked:true),MakeSigned("B","Seen.",null,isLocked:false),
				MakeCharge("C",null) };
			ProceduresEntered proceduresEntered=ProcedureSaves.CreateQuickCharges(listProcedureSaves,(x,procedure) => null);
			Assert.AreEqual(3,proceduresEntered.Entered.Count);
			JsonArray jsonArrayEdited=_kit.GetBody()["EditedEntries"]!.AsArray();
			Assert.AreEqual("Seen.\r\nTwice.",(string)_kit.GetBody()["Entries"]![0]!["Note"]!);
			AssertJson("{'SigIsTopaz':true,'Signature':'sealed A'}",jsonArrayEdited[0]!["DeviceSignature"]!.AsObject());
			AssertJson("{'SigIsTopaz':false,'Signature':'sealed B'}",jsonArrayEdited[1]!["DeviceSignature"]!.AsObject());
			CollectionAssert.AreEqual(new[] { true,false,false },jsonArrayEdited.Select(x => x!["IsLocked"]!=null).ToArray());
			CollectionAssert.AreEqual(new long[] { 8,7,7 },jsonArrayEdited.Select(x => (long)x!["SignerUserNum"]!).ToArray());
			//The 16 characters of the key, as the signature box makes them: of the note with its line ends as line feeds, and the signer's number.
			CollectionAssert.AreEqual(new[] { ExpectedKeyText("Seen.\nTwice.8"),ExpectedKeyText("Seen.7"),null },jsonArrayEdited.Select(x => (string?)x!["ExpectedKeyText"]).ToArray());
			Assert.IsNull(jsonArrayEdited[2]!["DeviceSignature"]);
			_kit.AssertRequests("POST /procedurelogs/Batch");
		}

		private static string ExpectedKeyText(string keyText) {
			return Convert.ToBase64String(System.Security.Cryptography.MD5.HashData(System.Text.Encoding.UTF8.GetBytes(keyText)).Select(x => x<0x80 ? x : (byte)'?').ToArray());
		}

		///<summary>409 signature_stale: the note would be stored with another text than the one signed. That charge is left out and named, and the others go again.</summary>
		[TestMethod]
		public void QuickCharge_ANoteThatIsNotTheOneSigned_IsNotStored_AndIsNamed() {
			_kit.ServeCreate(call => {
				if(call.Body["EditedEntries"] is JsonArray jsonArray && jsonArray.Count==3) {
					throw Refused(409,"signature_stale","The note is not the one that was signed.",entry:0);
				}
			});
			ProcedureSave procedureSave=MakeCharge("A",null);
			procedureSave.Signature=null;
			procedureSave.SignatureMade=new ProcNoteSignatureMade("Other.7","sealed",isTopaz:true);
			ProceduresEntered proceduresEntered=ProcedureSaves.CreateQuickCharges(new List<ProcedureSave> { procedureSave,MakeCharge("B",null),MakeCharge("C",null) },(x,procedure) => null);
			Assert.AreEqual((2,1),(proceduresEntered.Entered.Count,proceduresEntered.Refused.Count));
			StringAssert.Contains(ProcedureSaves.GetTextRefused(proceduresEntered.Refused),"Not entered: Z0001 #3 MO\r\nThe note is not the one that was signed.");
			string source=ApiAreaTests.ReadSource("OpenPmsDental","Forms","FormProcEdit.Routed.cs");
			StringAssert.Contains(source,"bool isSignedAfter=isDeviceSigned && !IsUnsaved;");
			StringAssert.Contains(source,"if(isTextChanged || procedureSave.Signature!=null || procedureSave.SignatureMade!=null) {");
		}
		#endregion A quick charge of several, of different persons

		#region What they sign
		[TestMethod]
		public void Save_WithAnotherSigner_SaysWhoInTheHeaderAlone() {
			B.Procedure procedureOld=MakeProcedure(41);
			_kit.Store(procedureOld);
			_kit.ServeSave();
			string token=ChangeUser();
			_kit.TakeRequests();
			ProcedureSave procedureSave=new ProcedureSave(procedureOld.Copy(),procedureOld) { Note="Seen.",Signature=MakeSignature(),Signer=_apiSigners.Get() };
			ProcedureSaves.Save(procedureSave,null);
			CollectionAssert.AreEqual(new[] { "","Bearer "+token },GetSignerHeaders(),"Not with the read.");
			RecordedRequest recordedRequest=_kit.Server.GetRequests().Last();
			Assert.AreNotEqual("Bearer "+token,recordedRequest.GetHeader("Authorization"),"The signed-in user saves it.");
			Assert.IsFalse((recordedRequest.PathAndQuery+recordedRequest.Body).Contains(token));
			//A refusal, and what the logs write of it, never has it.
			_kit.Api.RefusalNext=new FakeSetupListsApi.Refusal(403,"signer_session","The signer's session is not accepted",
				x => x["detail"]="The session has ended, or it is another client's. Nothing was saved; the person who signs has to sign in again.");
			ApiException ex=Assert.ThrowsExactly<ApiForbiddenException>(() => ProcedureSaves.Save(procedureSave,null));
			Assert.AreEqual("The session has ended, or it is another client's. Nothing was saved; the person who signs has to sign in again.",ProcedureCalls.GetUserText(ex));
			Assert.IsFalse(ex.ToString().Contains(token));
			_kit.AssertNotLogged(token);
			_kit.AssertNotLogged("Bearer");
		}

		[TestMethod]
		public void Save_AfterALostAnswer_SignedByAnother_IsAnotherSave() {
			B.Procedure procedureOld=MakeProcedure(41);
			_kit.Store(procedureOld);
			_kit.ServeSave();
			B.Procedure procedure=procedureOld.Copy();
			ProcedureSave procedureSave=new ProcedureSave(procedure,procedureOld) { Note="Seen.",Signature=MakeSignature() };
			_kit.Api.CountAnswersToLose=5;
			Assert.ThrowsExactly<ApiUnavailableException>(() => ProcedureSaves.Save(procedureSave,null));
			_kit.Api.CountAnswersToLose=0;
			ChangeUser();
			_kit.Server.ClearRequests();
			procedureSave.Signer=_apiSigners.Get();
			ProcedureSaves.Save(procedureSave,null);
			_kit.AssertRequests("GET /procedurelogs/41","POST /procedurelogs/41/Save");
		}

		[TestMethod]
		public void SignerWhoseSessionEnded_SignsInAgain_AndNothingIsSaved() {
			B.Procedure procedureOld=MakeProcedure(41);
			_kit.Store(procedureOld);
			_kit.ServeSave();
			_kit.Server.AccessTokenLifetime=TimeSpan.FromSeconds(1);//refreshed with each use
			ChangeUser();
			_kit.Server.EndAllSessions();
			_kit.Server.AccessTokenLifetime=TimeSpan.FromMinutes(15);
			ApiSession apiSession=OpenAgain();
			_kit.TakeRequests();
			ProcedureSave procedureSave=new ProcedureSave(procedureOld.Copy(),procedureOld) { Note="Seen.",Signer=_apiSigners.Get() };
			ApiException ex=Assert.ThrowsExactly<ApiException>(() => ProcedureSaves.Save(procedureSave,null));
			Assert.AreEqual((ApiSigner.CodeSignerSession,"The sign-in of the user who signs has ended. Click Change User and sign in again."),(ex.Code,ProcedureCalls.GetUserText(ex)));
			_kit.AssertRequests("GET /procedurelogs/41","POST /auth/sessions/Refresh");
			apiSession.SignOut();
		}

		///<summary>The program's own session, opened again after every session ended.</summary>
		private ApiSession OpenAgain() {
			ApiSession apiSession=ApiSession.Open(ProcedureCalls.GetSession().Transport,TimeProvider.System,7,ApiAuthMethod.Password,"WORKSTATION-1");
			OpenPmsDentalBusiness.Api.Rows.ApiRows.FuncGetSessionOverride=() => apiSession;
			return apiSession;
		}

		[TestMethod]
		public void NewProcedure_AndTheCpoeMark_AreTheProvidersWhoTookTheWindow() {
			_kit.ServeCreate();
			string token=ChangeUser();
			_kit.TakeRequests();
			B.Procedure procedure=MakeProcedure(ProcedureSaves.PROCNUM_UNSAVED,x => { x.ProcStatus=B.ProcStat.C; x.IsLocked=true; });
			ProcedureSaves.Create(new ProcedureSave(procedure,procedure.Copy()) { Note="Seen.",Signature=MakeSignature(),NoBillIns=true,Signer=_apiSigners.Get() },null);
			AssertJson("{'IsLocked':true,'NoBillIns':true,'Signature':{'BoxHeight':79,'BoxWidth':362,'Strokes':[[[1,2]]]}}",_kit.GetBody()["Edited"]);
			CollectionAssert.AreEqual(new[] { "Bearer "+token },GetSignerHeaders());
			//The window closes while the mark is still being sent: it is sent first, then they are signed out.
			_kit.Api.Serve(ApiOperations.SetProceduresCpoe,call => new JsonObject { ["ProcNums"]=call.Body["ProcNums"]!.DeepClone() });
			_kit.TakeRequests();
			ApiSigners apiSignersTaken=_apiSigners.HandOver();
			_apiSigners.Dispose();
			_kit.AssertRequests();
			ProcedureSaves.MarkCpoeInBackground(41,apiSignersTaken).Wait();
			CollectionAssert.AreEqual(new[] { "Bearer "+token },GetSignerHeaders());
			AssertJson("{'ProcNums':[41],'Source':'EditProcedure'}",_kit.GetBody());//with its line in the Audit Trail
			_kit.AssertRequests("POST /procedurelogs/Cpoe","POST /auth/sessions/SignOut");
		}

		[TestMethod]
		public void SignNote_ByAnother_TakesTheirKeyText_AndSignsAsThem() {
			_kit.Api.Documents["/procedurelogs/41/SignatureKey"]=new JsonObject { ["ProcNoteNum"]=71,["KeyText"]="key of 41 for user 8" };
			_kit.Api.Serve(ApiOperations.SignProcedureNotes,call => new JsonObject { ["Signed"]=new JsonArray(),["Skipped"]=new JsonArray() });
			B.Userod userod=new B.Userod { UserNum=8 };
			B.ProcNoteSignResult result=B.ProcNoteEditing.Sign(new List<long> { 41 },userod,x => ("x",false),x => false)[0];
			Assert.AreEqual((false,"The user who signs is not signed in to the OpenPMS API. Click Change User and sign in again."),(result.IsSigned,result.Reason));
			_kit.AssertRequests();
			string token=ChangeUser();
			_kit.TakeRequests();
			Assert.IsTrue(B.ProcNoteEditing.Sign(new List<long> { 41 },userod,x => ("sealed: "+x,false),x => false,_apiSigners.Get())[0].IsSigned);
			CollectionAssert.AreEqual(new[] { "Bearer "+token,"Bearer "+token },GetSignerHeaders());
			Assert.AreEqual("sealed: key of 41 for user 8",(string?)_kit.GetBody()["Signatures"]![0]!["Signature"]);
			Assert.IsFalse(B.ProcNoteEditing.Sign(new List<long> { 41 },new B.Userod { UserNum=7 },x => ("x",false),x => false,_apiSigners.Get())[0].IsSigned,
				"Nor does the signed-in user sign with another's sign-in.");
		}

		[TestMethod]
		public void GroupNote_ItsTwoSignatures_AreOneSave_EachItsOwnPersons() {
			_kit.Api.Serve(ApiOperations.CreateProcedureGroupNote,call => MakeGroupNote(51));
			_kit.Api.Serve(ApiOperations.UpdateProcedureGroupNote,call => MakeGroupNote(51));
			string token=ChangeUser();
			string token2=ChangeUser(9,box:2);
			_kit.TakeRequests();
			B.Procedure procedureGroup=MakeProcedure(ProcedureSaves.PROCNUM_UNSAVED,x => { x.Note="For both."; x.ProcDate=new DateTime(2026,12,20); });
			GroupNotesApi.Create(procedureGroup,new List<long> { 41,42 },new List<long> { 41 },isLocked:true,MakeSignature(),MakeSignature(),_apiSigners.Get(),_apiSigners.Get(2));
			JsonObject body=_kit.GetBody();
			AssertJson("[41]",body["ProcNumsJoined"]);
			AssertJson("{'BoxHeight':79,'BoxWidth':362,'Strokes':[[[1,2]]]}",body["Signature2"]);
			Assert.IsTrue((bool)body["IsLocked"]!);
			Assert.AreEqual(("Bearer "+token,"Bearer "+token2),(GetSignerHeaders().Single(),GetSignerHeaders("Openpms-Signer2").Single()));
			Assert.AreEqual(51,procedureGroup.ProcNum);
			//Changed afterwards by the second one alone, the row as the window read it.
			B.Procedure procedureOld=MakeProcedure(51,x => { x.ProcDate=new DateTime(2026,12,20); x.ProvNum=2; });
			_kit.Store(procedureOld);
			procedureGroup=procedureOld.Copy();
			_kit.TakeRequests();
			GroupNotesApi.Save(procedureGroup,new GroupNoteSave { Signature2=MakeSignature(),Signer2=_apiSigners.Get(2),ProcedureGroupOld=procedureOld },null);
			CollectionAssert.AreEqual(new[] { "","" },GetSignerHeaders());
			Assert.AreEqual("Bearer "+token2,GetSignerHeaders("Openpms-Signer2").Last());
			Assert.AreEqual(FakeSetupListsApi.ETagOf(_kit.GetStored(51)),(string?)_kit.GetBody()["ETags"]!["51"]);
			_kit.AssertRequests("GET /procedurelogs/51","POST /procedurelogs/51/GroupNote");
			//Its date was changed elsewhere, which this save changes too.
			_kit.ChangeElsewhere(51,"ProcDate","2026-12-21");
			Assert.AreEqual("This procedure was changed on another computer. Close it and open it again to see the change.",Assert.ThrowsExactly<ApiPreconditionFailedException>(() =>
				GroupNotesApi.Save(procedureGroup,new GroupNoteSave { ProcDate=new DateTime(2026,12,22),ProcedureGroupOld=procedureOld },null)).Message);
			_kit.AssertRequests("GET /procedurelogs/51");
		}

		///<summary>Its answer was lost, and its window was closed. In the next window somebody else signs: the first one's strokes would be stored as theirs. Nothing is sent, and the next press asks again.</summary>
		[TestMethod]
		[DataRow(9L)]
		[DataRow(0L)]
		public void GroupNote_SignedByAnotherOneSince_IsNotSentAgain(long userNumSince) {
			int count=0;
			_kit.Api.Serve(ApiOperations.CreateProcedureGroupNote,call => MakeGroupNote(50+ ++count));
			ChangeUser();
			ApiSigner apiSignerFirst=_apiSigners.Get()!;
			if(userNumSince!=0) {
				ChangeUser(userNumSince,box:2);
			}
			ApiSigner? apiSignerSince=userNumSince==0 ? null : _apiSigners.Get(2);
			List<string> listAsked=new List<string>();
			void Create(ApiSigner? apiSigner,string answer) {
				B.Procedure procedureGroup=MakeProcedure(ProcedureSaves.PROCNUM_UNSAVED,x => { x.Note="For both."; x.ProcDate=new DateTime(2026,12,20); });
				GroupNotesApi.Create(procedureGroup,new List<long> { 41,42 },new List<long>(),isLocked:false,MakeSignature(),apiSigner:apiSigner,funcAskAgain:x => {
					listAsked.Add(x.Code);
					return answer;
				});
			}
			_kit.Api.CountAnswersToLose=10;
			Assert.ThrowsExactly<ApiUnavailableException>(() => Create(apiSignerFirst,""));
			_kit.Api.CountAnswersToLose=0;
			_kit.TakeRequests();
			for(int i=1;i<=2;i++) {
				ApiException apiException=Assert.ThrowsExactly<ApiException>(() => Create(apiSignerSince,OpenPmsDentalBusiness.Api.Ledger.EnteredAgain.ChoiceSame));
				Assert.AreEqual(ProcedureCalls.CodeSignedByAnother,apiException.Code);
				StringAssert.StartsWith(ProcedureCalls.GetUserText(apiException),"The first one was signed by another person");
				Assert.AreEqual(i,listAsked.Count,"It is asked again each time.");
			}
			_kit.AssertRequests();
			Create(apiSignerSince,OpenPmsDentalBusiness.Api.Ledger.EnteredAgain.ChoiceOther);
			Assert.AreEqual(2,count);
		}

		private static JsonObject MakeGroupNote(long procNum) {
			return new JsonObject { ["ProcNum"]=procNum,["PatNum"]=5,["ProvNum"]=2,["ProcDate"]="2026-12-20",["Note"]="For both.",["UserNum"]=8,["UserNum2"]=9,["IsSigned"]=true,
				["ProcNums"]=new JsonArray(41,42) };
		}
		#endregion What they sign

		#region Beside the signature
		[TestMethod]
		public void AnEmptiedBox_TakesTheSignatureAway_AndKeepsTheText() {
			B.Procedure procedureOld=MakeProcedure(41,x => { x.Note="Seen."; x.Signature="sealed"; });
			_kit.Store(procedureOld);
			_kit.ServeSave();
			ProcedureSaves.Save(new ProcedureSave(procedureOld.Copy(),procedureOld) { Note="Seen.",ProcNoteNumSeen=70,Signature=ProcedureNotesApi.MakeEmptied() },null);
			AssertJson("{'Note':'Seen.','ProcNoteNumSeen':70,'Signature':{'Strokes':[]}}",_kit.GetBody());
		}

		[TestMethod]
		public void Lock_AndTheClickedBox_GoWithTheSave() {
			B.Procedure procedureOld=MakeProcedure(41,x => x.ProcStatus=B.ProcStat.C);
			_kit.Store(procedureOld);
			_kit.ServeSave((call,jsonObject) => {
				jsonObject["IsLocked"]=call.Body["IsLocked"]?.DeepClone()??false;
				jsonObject["NoBillIns"]=call.Body["NoBillIns"]?.DeepClone()??false;
			});
			B.Procedure procedure=procedureOld.Copy();
			procedure.IsLocked=true;
			procedure.NoBillIns=true;
			ProcedureSaves.Save(new ProcedureSave(procedure,procedureOld) { NoBillIns=true },null);
			AssertJson("{'IsLocked':true,'NoBillIns':true}",_kit.GetBody());
			Assert.AreEqual((true,true),(procedure.IsLocked,procedure.NoBillIns));
			//The program's words when the practice does not lock.
			procedure=procedureOld.Copy();
			procedure.IsLocked=true;
			_kit.Store(procedureOld);
			_kit.Api.RefusalNext=Refused(409,"locking_off","The practice does not lock procedures.");
			Assert.AreEqual("The practice does not lock procedures.",ProcedureCalls.GetUserText(Assert.ThrowsExactly<ApiException>(
				() => ProcedureSaves.Save(new ProcedureSave(procedure,procedureOld),null))));
			//The box was not clicked, and the mark went another way: nothing is said of it.
			procedure=procedureOld.Copy();
			procedure.ProcFee=130;
			ProcedureSaves.Save(new ProcedureSave(procedure,procedureOld),null);
			AssertJson("{'Procedure':{'ProcFee':130}}",_kit.GetBody());
		}

		[TestMethod]
		public void ADevicesSignature_OnAnAppendedNote_IsMadeWithItsKeyText_AndSentBackWithItsTime() {
			_kit.Api.Serve(ApiOperations.GetAppendedNoteSignatureKey,call => new JsonObject { ["ProcNoteNum"]=71,["AppendedAt"]="2026-12-22T09:00:00.1234567-08:00",
				["KeyText"]="key of "+(string)call.Body["Note"]! });
			int countAppended=0;
			_kit.Api.Serve(ApiOperations.SaveProcedureNote,call => {
				countAppended++;
				return new JsonObject { ["Saved"]=true,["ProcNote"]=new JsonObject { ["ProcNoteNum"]=72,["ProcNum"]=41,["PatNum"]=5,["Note"]="Old. Added.",["UserNum"]=7,
					["Signature"]="sealed",["SigIsTopaz"]=true } };
			});
			object window=new object();
			Assert.AreEqual("Old. Added.",ProcedureNotesApi.AppendSigned(window,41,"Added.",x => ("sealed: "+x,true)).Note);
			AssertJson("{'AppendNote':true,'DeviceSignature':{'SigIsTopaz':true,'Signature':'sealed: key of Added.'},'Note':'Added.','ProcNoteNumSeen':71,"
				+"'AppendedAt':'2026-12-22T09:00:00.1234567-08:00'}",_kit.GetBody());
			_kit.AssertRequests("POST /procedurelogs/41/AppendSignatureKey","POST /procedurelogs/41/Note");
			//The note changed in between, or more than 15 minutes went by.
			_kit.Api.ActionBeforeWrite=() => _kit.Api.ActionBeforeWrite=() => _kit.Api.RefusalNext=Refused(409,"signature_stale","The note changed since. Sign again.");
			Assert.AreEqual("The note changed since. Sign again.",ProcedureCalls.GetUserText(Assert.ThrowsExactly<ApiException>(
				() => ProcedureNotesApi.AppendSigned(window,41,"Added.",x => ("sealed: "+x,true)))));
			//Its answer was lost: a second click, which makes another signature, adds the text no second time.
			int count=countAppended;
			_kit.Api.ActionBeforeWrite=() => _kit.Api.ActionBeforeWrite=() => _kit.Api.CountAnswersToLose=5;
			Assert.ThrowsExactly<ApiUnavailableException>(() => ProcedureNotesApi.AppendSigned(window,41,"Added.",x => ("one",true)));
			_kit.Api.CountAnswersToLose=0;
			Assert.AreEqual("idempotency_mismatch",Assert.ThrowsExactly<ApiException>(() => ProcedureNotesApi.AppendSigned(window,41,"Added.",x => ("two",true))).Code);
			Assert.AreEqual(count+1,countAppended);
			//No signature was made: nothing is added.
			_kit.TakeRequests();
			Assert.ThrowsExactly<ApiException>(() => ProcedureNotesApi.AppendSigned(new object(),41,"Added.",x => ("",true)));
			_kit.AssertRequests("POST /procedurelogs/41/AppendSignatureKey");
		}
		#endregion Beside the signature
	}
}
