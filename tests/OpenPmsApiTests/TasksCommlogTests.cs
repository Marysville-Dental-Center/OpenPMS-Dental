// MA-ROUTE-TASKS (docs/specs/api-tasks-commlog.md, section 11): commlogs through the OpenPMS API: the window with its autosave, an answer that is lost, the API away, the
// program closing; what the program records by itself; a referral source's entries, a delete, the recall undo.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text.Json.Nodes;
using CodeBase;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.TasksArea;
using B=OpenPmsDentalBusiness;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class TasksCommlogTests {
		private const BindingFlags FLAGS=BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public;
		private static readonly DateTime _dateTime=new DateTime(2026,3,4,9,30,0);
		private TasksKit _kit=null!;

		[TestInitialize]
		public void TestInitialize() {
			_kit=new TasksKit();
			TasksKit.FillDefs(new B.Def { DefNum=41,Category=B.DefCat.CommLogTypes,ItemName="Misc",ItemValue="MISC" },
				new B.Def { DefNum=42,Category=B.DefCat.CommLogTypes,ItemName="Recall",ItemValue="RECALL",ItemOrder=1 });
			_kit.ServeCreate<B.Commlog>(ApiOperations.CreateCommlog,(call,row) => row["DateTEntry"]="2026-03-04T09:31:00-05:00");
			_kit.ServeRow<B.Commlog>(ApiOperations.UpdateCommlog);
			_kit.ServeDelete<B.Commlog>(ApiOperations.DeleteCommlog);
			_kit.Api.Serve(ApiOperations.CreateCommlogs,call => new JsonObject { ["Items"]=new JsonArray(call.Body["Items"]!.AsArray().Select(x => {
				JsonObject row=TasksKit.ToJson(new B.Commlog { CommlogNum=_kit.Api.NextKey(),CommDateTime=_dateTime });
				TasksKit.Take(row,x!.AsObject());
				return (JsonNode)new JsonObject { ["Commlog"]=row,["Created"]=true };
			}).ToArray()) });
		}

		[TestCleanup]
		public void TestCleanup() {
			_kit.Dispose();
		}

		private static B.Commlog NewCommlog(string note="Called") {
			return new B.Commlog { IsNew=true,PatNum=0,CommDateTime=_dateTime,CommType=41,Mode_=B.CommItemMode.Phone,SentOrReceived=B.CommSentOrReceived.Received,Note=note,
				UserNum=TasksKit.UserNumMe,Signature="" };
		}

		private B.Commlog StoredCommlog(string note="Called",long commlogNum=31) {
			B.Commlog commlog=NewCommlog(note);
			commlog.IsNew=false;
			commlog.CommlogNum=commlogNum;
			_kit.Store(commlog);
			return commlog;
		}

		#region The entry of a window
		[TestMethod]
		public void ANewEntry_IsOneCall_AndSavedAgainIsAChange() {
			B.Commlog commlog=NewCommlog();
			CommlogWindowSave commlogWindowSave=new CommlogWindowSave(commlog);
			commlogWindowSave.Save(commlog,isAutosave:true);
			_kit.AssertBody("{'PatNum':null,'CommDateTime':'"+ToText(_dateTime)+"','CommType':41,'Note':'Called','Mode_':'Phone','SentOrReceived':'Received','UserNum':7,"
				+"'DateTimeEnd':null,'CommSource':'User','ProgramNum':null,'ReferralNum':null,'CommReferralBehavior':'None','Autosave':true}");
			Assert.AreEqual(901,commlog.CommlogNum);
			Assert.AreEqual(2026,commlog.DateTEntry.Year);
			commlog.Note="Called, no answer";
			_kit.TakeRequests();
			commlogWindowSave.Save(commlog,isAutosave:true);
			_kit.AssertBody("{'Note':'Called, no answer','OfNewEntry':'Autosave'}");
			_kit.AssertRequests("GET /commlogs/901","PUT /commlogs/901");
			commlogWindowSave.Save(commlog,isAutosave:false);
			_kit.AssertBody("{'Note':'Called, no answer','OfNewEntry':'Save'}");//nothing differs: the API writes the line the window's Save always writes
		}

		private static string ToText(DateTime dateTime) {
			return new DateTimeOffset(dateTime).ToString("yyyy-MM-dd'T'HH:mm:sszzz",System.Globalization.CultureInfo.InvariantCulture);
		}

		[TestMethod]
		public void ALostAnswer_MakesNoSecondEntry_AndLosesNothingTypedSince() {
			B.Commlog commlog=NewCommlog();
			CommlogWindowSave commlogWindowSave=new CommlogWindowSave(commlog);
			_kit.Api.CountAnswersToLose=2;//the transport sends it a second time by itself
			Assert.ThrowsExactly<ApiUnavailableException>(() => commlogWindowSave.Save(commlog,isAutosave:true));
			commlog.Note="Called, and typed on";
			commlogWindowSave.Save(commlog,isAutosave:false);
			Assert.AreEqual(1,_kit.Api.Documents.Count);
			Assert.AreEqual("Called, and typed on",_kit.Stored<B.Commlog>(901).Note);
			Assert.AreEqual(901,commlog.CommlogNum);
		}

		[TestMethod]
		public void ALostAnswerToSave_PressedAgainUnchanged_IsNoChangeOfTheEntry() {
			B.Commlog commlog=NewCommlog();
			CommlogWindowSave commlogWindowSave=new CommlogWindowSave(commlog);
			_kit.Api.CountAnswersToLose=2;
			Assert.ThrowsExactly<ApiUnavailableException>(() => commlogWindowSave.Save(commlog,isAutosave:false));
			_kit.TakeRequests();
			commlogWindowSave.Save(commlog,isAutosave:false);
			_kit.AssertRequests("POST /commlogs");
		}

		[TestMethod]
		public void AnEntrySomeoneElseChanged_IsRefused_AndNothingIsWritten() {
			B.Commlog commlog=StoredCommlog();
			CommlogWindowSave commlogWindowSave=new CommlogWindowSave(commlog.Copy());
			StoredCommlog("Their text");
			commlog.Note="My text";
			ApiPreconditionFailedException ex=Assert.ThrowsExactly<ApiPreconditionFailedException>(() => commlogWindowSave.Save(commlog,isAutosave:false));
			StringAssert.Contains(ex.Message,"commlog entry");
			_kit.AssertRequests("GET /commlogs/31");
			Assert.AreEqual("Their text",_kit.Stored<B.Commlog>(31).Note);
		}

		[TestMethod]
		public void AnAnswerLostOnAChange_IsNotAnotherUsersChange() {
			B.Commlog commlog=StoredCommlog();
			CommlogWindowSave commlogWindowSave=new CommlogWindowSave(commlog.Copy());
			commlog.Note="Changed";
			_kit.Api.CountAnswersToLose=1;
			try {
				commlogWindowSave.Save(commlog,isAutosave:false);
			}
			catch(ApiException) {
				commlogWindowSave.Save(commlog,isAutosave:false);
			}
			Assert.AreEqual("Changed",_kit.Stored<B.Commlog>(31).Note);
		}

		[TestMethod]
		public void AWindowOpenForLongerThanADay_SavesAsAnyChange() {
			B.Commlog commlog=NewCommlog();
			CommlogWindowSave commlogWindowSave=new CommlogWindowSave(commlog);
			commlogWindowSave.Save(commlog,isAutosave:true);
			commlog.Note="The next day";
			_kit.Api.RefusalNext=new FakeSetupListsApi.Refusal(403,"not_new","Not a new entry");
			commlogWindowSave.Save(commlog,isAutosave:false);
			_kit.AssertBody("{'Note':'The next day'}");
			Assert.AreEqual("The next day",_kit.Stored<B.Commlog>(901).Note);
		}

		[TestMethod]
		public void APadsSignature_IsSentAsOne_AndAnEntrySignedSoCanBeChanged() {
			B.Commlog commlog=NewCommlog();
			commlog.Signature="ABCDEF";
			commlog.SigIsTopaz=true;
			new CommlogWindowSave(commlog).Save(commlog,isAutosave:false);
			Assert.AreEqual("ABCDEF",(string?)_kit.GetBody()["Signature"]);
			Assert.IsTrue((bool)_kit.GetBody()["SigIsTopaz"]!);
			B.Commlog commlogSigned=StoredCommlog();
			commlogSigned.Signature="ABCDEF";
			commlogSigned.SigIsTopaz=true;
			_kit.Store(commlogSigned);
			CommlogWindowSave commlogWindowSave=new CommlogWindowSave(commlogSigned.Copy());
			commlogSigned.DateTimeEnd=_dateTime.AddMinutes(5);
			commlogWindowSave.Save(commlogSigned,isAutosave:false);
			_kit.AssertBody("{'DateTimeEnd':'"+ToText(_dateTime.AddMinutes(5))+"'}");
			commlogWindowSave=new CommlogWindowSave(commlogSigned.Copy());
			commlogSigned.Signature="";//signed again with the mouse later: an empty signature is nobody's pad
			commlogWindowSave.Save(commlogSigned,isAutosave:false);
			_kit.AssertBody("{'Signature':'','SigIsTopaz':false}");
		}

		[TestMethod]
		public void ClosedWithoutSaving_WhatAnAutosaveStoredIsDeleted_AlsoOneWithoutAnAnswer() {
			B.Commlog commlog=NewCommlog();
			new CommlogWindowSave(commlog).Discard();
			_kit.AssertRequests();//nothing was ever sent: the API is not asked
			CommlogWindowSave commlogWindowSave=new CommlogWindowSave(commlog);
			commlogWindowSave.Save(commlog,isAutosave:true);
			_kit.TakeRequests();
			commlogWindowSave.Discard();
			_kit.AssertRequests("GET /commlogs/901","DELETE /commlogs/901?Reason=AutosaveDiscarded");
			commlogWindowSave=new CommlogWindowSave(NewCommlog());
			_kit.Api.CountAnswersToLose=2;
			Assert.ThrowsExactly<ApiUnavailableException>(() => commlogWindowSave.Save(NewCommlog(),isAutosave:true));
			commlogWindowSave.Discard();
			Assert.AreEqual(0,_kit.Api.Documents.Count);
		}
		#endregion The entry of a window

		#region The window
		private static FrmCommItem Open(B.Commlog commlog) {
			FrmCommItem frmCommItem=new FrmCommItem(commlog);
			WpfGalleryKit.RaiseLoad(frmCommItem);
			return frmCommItem;
		}

		///<summary>So that it no longer listens for the program closing.</summary>
		private static void Close(FrmCommItem frmCommItem) {
			Call(frmCommItem,"FrmCommItem_FormClosing",null,new System.ComponentModel.CancelEventArgs());
		}

		private static void SetText(FrmCommItem frmCommItem,string field,string text) {
			object textBox=typeof(FrmCommItem).GetField(field,FLAGS)!.GetValue(frmCommItem)!;
			textBox.GetType().GetProperty("Text")!.SetValue(textBox,text);
		}

		private static void Call(FrmCommItem frmCommItem,string method,params object?[] arrayArgs) {
			typeof(FrmCommItem).GetMethod(method,FLAGS)!.Invoke(frmCommItem,arrayArgs.Length==0 ? new object?[] { null,EventArgs.Empty } : arrayArgs);
		}

		[TestMethod]
		public void Window_Save_StoresTheEntry_AndARefusalKeepsWhatWasTyped() {
			WpfGalleryKit.RunSta(() => {
				B.Commlog commlog=NewCommlog("");
				FrmCommItem frmCommItem=Open(commlog);
				SetText(frmCommItem,"textNote","Typed");
				_kit.Api.RefusalNext=new FakeSetupListsApi.Refusal(403,"forbidden","Not authorized for Commlog Create");
				Assert.IsFalse(frmCommItem.SaveAndClose());
				Assert.AreEqual(1,_kit.ListShown.Count);
				Assert.IsFalse(frmCommItem.IsDialogOK);
				Assert.IsTrue(frmCommItem.HasUnsavedChanges());
				Assert.IsTrue(frmCommItem.SaveAndClose());
				Assert.AreEqual("Typed",_kit.Stored<B.Commlog>(901).Note);
				Assert.AreEqual("901 False",commlog.CommlogNum+" "+commlog.IsNew,"the caller's entry has its number");
				Close(frmCommItem);
			});
		}

		[TestMethod]
		public void Window_TheProgramCloses_AndTheApiIsAway_TheEntryIsKeptHere_AndEnteredOnceAtTheNextSignIn() {
			WpfGalleryKit.RunSta(() => {
				FrmCommItem frmCommItem=Open(NewCommlog(""));
				SetText(frmCommItem,"textNote","Typed before the shutdown");
				_kit.Api.CountAnswersToLose=2;
				ODEvent.Fire(ODEventType.CommItemSave,"ShutdownAllWorkstations");
				Close(frmCommItem);
			});
			B.CommlogsKept commlogsKept=B.CommlogsKept.ForCurrentUser();
			Assert.AreEqual("Typed before the shutdown",commlogsKept.GetAll().Single().Note);
			foreach(string path in System.IO.Directory.GetFiles(_kit.FolderKept)) {
				Assert.IsFalse(System.Text.Encoding.UTF8.GetString(System.IO.File.ReadAllBytes(path)).Contains("Typed"),"protected by Windows");
			}
			Assert.AreEqual(0,commlogsKept.SendAgain().Count);
			Assert.AreEqual(1,_kit.Api.Documents.Count,"the lost one and this are one entry");
			Assert.AreEqual(0,commlogsKept.GetAll().Count);
			Assert.IsFalse(_kit.ListLog.Any(x => x.Contains("Typed")));
		}

		[TestMethod]
		public void Window_TheProgramCloses_AFieldDoesNotRead_TheEntryIsOffered() {
			WpfGalleryKit.RunSta(() => {
				FrmCommItem frmCommItem=Open(NewCommlog(""));
				SetText(frmCommItem,"textNote","Typed");
				SetText(frmCommItem,"textDateTime","3/4/26 9:");
				ODEvent.Fire(ODEventType.CommItemSave,"ShutdownAllWorkstations");
				Close(frmCommItem);
				_kit.AssertRequests();
				B.CommlogsKept commlogsKept=B.CommlogsKept.ForCurrentUser();
				List<B.CommlogKept> listKept=commlogsKept.SendAgain();
				Assert.AreEqual(1,listKept.Count);
				List<string> listAsked=new List<string>();
				CommlogL.FuncAskOverride=x => {
					listAsked.Add(x);
					return true;
				};
				CommlogL.FuncShowOverride=x => {
					WpfGalleryKit.RaiseLoad(x);
					Assert.IsTrue(x.HasUnsavedChanges());
					bool isSaved=x.SaveAndClose();
					Close(x);
					return isSaved;
				};
				try {
					CommlogL.Offer(commlogsKept,listKept);
				}
				finally {
					CommlogL.FuncAskOverride=null;
					CommlogL.FuncShowOverride=null;
				}
				Assert.AreEqual(1,listAsked.Count);
				Assert.AreEqual("Typed",_kit.Stored<B.Commlog>(901).Note);
				Assert.AreEqual(0,commlogsKept.GetAll().Count);
			});
		}

		[TestMethod]
		public void Kept_ForAnotherUserOrPractice_IsNotOffered() {
			B.CommlogsKept Make(string practice,long userNum) {
				return new B.CommlogsKept(_kit.FolderKept,practice,userNum,TimeProvider.System);
			}
			Assert.IsTrue(Make("a/b",7).Keep(NewCommlog()));
			Assert.AreEqual("1 0 0",Make("a/b",7).GetAll().Count+" "+Make("a/b",8).GetAll().Count+" "+Make("a/c",7).GetAll().Count);
		}
		#endregion The window

		#region Card numbers (api-ledger.md, section 9, number 80)
		private const string TYPED=OpenPmsDentalTests.TypedNoteCases.Typed;
		private const string STORED=OpenPmsDentalTests.TypedNoteCases.Stored;
		///<summary>Of an entry without a patient: the window would read the patient from a database.</summary>
		private const string STORED_NOPLAN=OpenPmsDentalTests.TypedNoteCases.StoredWithoutPlan;

		private static B.Commlog NewCommlogOfPatient(string note) {
			B.Commlog commlog=NewCommlog(note);
			commlog.PatNum=5;
			return commlog;
		}

		private void AssertNoCardNumberWasSent() {
			Assert.IsFalse(_kit.Server.GetRequests().Any(x => x.Body.Contains("4111")),"No whole card number reaches the API.");
		}

		[TestMethod]
		public void ACardNumber_IsMaskedBeforeAnEntryIsSent_NewAutosavedChangedAndRecorded() {
			B.Commlog commlog=NewCommlogOfPatient(TYPED);
			CommlogWindowSave commlogWindowSave=new CommlogWindowSave(commlog);
			commlogWindowSave.Save(commlog,isAutosave:true);
			Assert.AreEqual(STORED,_kit.Stored<B.Commlog>(901).Note);
			commlog.Note=TYPED+", again";
			commlogWindowSave.Save(commlog,isAutosave:false);
			Assert.AreEqual(STORED+", again",_kit.Stored<B.Commlog>(901).Note);
			B.Commlogs.InsertMany(new List<B.Commlog> { NewCommlogOfPatient(TYPED) },B.CommlogOrigin.Appointment);
			Assert.AreEqual(STORED,(string?)_kit.GetBody()["Items"]![0]!["Note"]);
			AssertNoCardNumberWasSent();
			B.Commlogs.InsertMany(new List<B.Commlog> { NewCommlogOfPatient(TYPED) },B.CommlogOrigin.TextMessage);
			Assert.AreEqual(TYPED,(string?)_kit.GetBody()["Items"]![0]!["Note"],"What was sent, as it was sent.");
		}

		[TestMethod]
		public void AnOldEntry_WithACardNumber_IsSentWithoutItsText_WhenNobodyChangedThat() {
			B.Commlog commlog=NewCommlogOfPatient(TYPED);
			commlog.IsNew=false;
			commlog.CommlogNum=31;
			_kit.Store(commlog);
			CommlogWindowSave commlogWindowSave=new CommlogWindowSave(commlog.Copy());
			commlog.DateTimeEnd=_dateTime.AddMinutes(5);
			commlogWindowSave.Save(commlog,isAutosave:false);
			_kit.AssertBody("{'DateTimeEnd':'"+ToText(_dateTime.AddMinutes(5))+"'}");
			AssertNoCardNumberWasSent();
			commlogWindowSave=new CommlogWindowSave(commlog.Copy());
			commlog.Note=TYPED+", again";
			commlogWindowSave.Save(commlog,isAutosave:false);
			Assert.AreEqual(STORED+", again",_kit.Stored<B.Commlog>(31).Note);
			AssertNoCardNumberWasSent();
		}

		///<summary>The signature is made over what is stored, else it is invalid from the start.</summary>
		[TestMethod]
		public void Window_ACardNumber_IsMaskedBeforeTheEntryIsSigned_AndKept() {
			WpfGalleryKit.RunSta(() => {
				FrmCommItem frmCommItem=Open(NewCommlog(""));
				SetText(frmCommItem,"textNote",TYPED);
				Call(frmCommItem,"SyncCommlogWithUI",false);
				string key=(string)typeof(FrmCommItem).GetMethod("GetSignatureKey",FLAGS)!.Invoke(frmCommItem,null)!;
				StringAssert.EndsWith(key,STORED_NOPLAN);
				_kit.Api.CountAnswersToLose=2;
				ODEvent.Fire(ODEventType.CommItemSave,"ShutdownAllWorkstations");
				Close(frmCommItem);
			});
			B.CommlogKept commlogKept=B.CommlogsKept.ForCurrentUser().GetAll().Single();
			Assert.AreEqual(STORED_NOPLAN+"|"+STORED_NOPLAN,commlogKept.Note+"|"+commlogKept.Body!["Note"]);
			AssertNoCardNumberWasSent();
		}

		///<summary>A signed note that its own filter would still change: the API refuses it instead of making its signature invalid.</summary>
		[TestMethod]
		public void Window_TheApiFindsACardNumberInASignedEntry_ItsWordsAreShown_AndTheWindowStaysOpen() {
			WpfGalleryKit.RunSta(() => {
				FrmCommItem frmCommItem=Open(NewCommlog(""));
				SetText(frmCommItem,"textNote","Typed");
				_kit.Api.RefusalNext=new FakeSetupListsApi.Refusal(422,"card_number","The note has a card number. Take it out and sign again.");
				Assert.IsFalse(frmCommItem.SaveAndClose());
				Assert.AreEqual("The note has a card number. Take it out and sign again.",_kit.ListShown.Single());
				Assert.IsFalse(frmCommItem.IsDialogOK);
				Assert.IsTrue(frmCommItem.HasUnsavedChanges());
				Close(frmCommItem);
			});
			Assert.AreEqual(0,_kit.Api.Documents.Count);
		}
		#endregion Card numbers

		#region What the program records by itself
		[TestMethod]
		public void SeveralEntries_AreOneCall_WithTheirOrigin_AndTheAuthorIsTheApis() {
			B.Commlog commlog=NewCommlog("Confirmation postcard printed");
			commlog.PatNum=5;
			commlog.Mode_=B.CommItemMode.Mail;
			B.Commlogs.InsertMany(new List<B.Commlog> { commlog,commlog.Copy() },B.CommlogOrigin.Postcard);
			JsonObject body=_kit.GetBody();
			Assert.AreEqual("Postcard",(string)body["Origin"]!);
			Assert.AreEqual(2,body["Items"]!.AsArray().Count);
			ClinicalKit.AssertJson(("{'PatNum':5,'CommDateTime':'"+ToText(_dateTime)+"','CommType':41,'Note':'Confirmation postcard printed','Mode_':'Mail','SentOrReceived':'Received',"
				+"'DateTimeEnd':null,'CommSource':'User','ProgramNum':null,'ReferralNum':null,'CommReferralBehavior':'None'}").Replace('\'','"'),body["Items"]![0]);
			_kit.AssertRequests("POST /commlogs/Batch");
			Assert.AreEqual(901,commlog.CommlogNum);
		}

		[TestMethod]
		public void MoreThan500_GoInSeveralCalls() {
			List<B.Commlog> listCommlogs=Enumerable.Range(1,501).Select(x => NewCommlog()).ToList();
			B.Commlogs.InsertMany(listCommlogs,B.CommlogOrigin.Postcard);
			_kit.AssertRequests("POST /commlogs/Batch","POST /commlogs/Batch");
			Assert.AreEqual(501,listCommlogs.Select(x => x.CommlogNum).Distinct().Count());
		}

		[TestMethod]
		public void ARecallList_SaysItsKind_AndTheProgramsWords() {
			B.Commlogs.InsertForRecallsOrReactivations(new List<(long,int)> { (5,0),(6,3) },B.CommItemMode.Email,0,B.CommItemTypeAuto.RECALL);
			_kit.AssertBody("{'Origin':'RecallList','Items':["
				+"{'PatNum':5,'Note':'Recall reminder.  Status None','Mode_':'Email','SentOrReceived':'Sent','DateTimeEnd':null,'CommSource':'User','ProgramNum':null,'ReferralNum':null,"
				+"'CommReferralBehavior':'None','TypeAuto':'RECALL'},"
				+"{'PatNum':6,'Note':'Recall reminder: 4  Status None','Mode_':'Email','SentOrReceived':'Sent','DateTimeEnd':null,'CommSource':'User','ProgramNum':null,'ReferralNum':null,"
				+"'CommReferralBehavior':'None','TypeAuto':'RECALL'}]}");
		}

		[TestMethod]
		public void RecordedAfterTheFact_ARefusalSaysWhatWasDone_AndTypedTextIsKept() {
			_kit.Api.RefusalNext=new FakeSetupListsApi.Refusal(403,"forbidden","Not authorized");
			Assert.IsFalse(CommlogL.TryRecord(NewCommlog("Saved note"),B.CommlogOrigin.Appointment,"The appointment is deleted, but its note was not saved in a commlog:",isTyped:true));
			StringAssert.StartsWith(_kit.ListShown.Single(),"The appointment is deleted");
			Assert.AreEqual("Saved note",B.CommlogsKept.ForCurrentUser().GetAll().Single().Note);
		}

		[TestMethod]
		public void TheRecallUndo_SendsHowManyWereShown_AndIsRefusedWhenThatChanged() {
			_kit.Api.Serve(ApiOperations.UndoRecallCommlogs,call => new JsonObject { ["DeletedCount"]=3 });
			B.Commlogs.RecallUndo(new DateTime(2026,3,4),3);
			_kit.AssertBody("{'Date':'2026-03-04','ExpectedCount':3}");
			_kit.Api.RefusalNext=new FakeSetupListsApi.Refusal(409,"count_changed","There are 4 now");
			Assert.ThrowsExactly<ApiException>(() => B.Commlogs.RecallUndo(new DateTime(2026,3,4),3));
		}
		#endregion What the program records by itself

		#region Referrals, deletes
		[TestMethod]
		public void AReferralsEntry_IsAdded_Changed_AndDeleted() {
			B.Commlog commlog=new B.Commlog { IsNew=true,CommDateTime=_dateTime,Note="Sent flowers",ReferralNum=12,UserNum=7,CommReferralBehavior=B.EnumCommReferralBehavior.TopAnchored };
			B.Commlogs.Insert(commlog,B.CommlogOrigin.Referral);
			Assert.AreEqual("Referral 12 TopAnchored",_kit.GetBody()["Origin"]+" "+_kit.GetBody()["Items"]![0]!["ReferralNum"]+" "+_kit.GetBody()["Items"]![0]!["CommReferralBehavior"]);
			_kit.Store(commlog);
			B.Commlog commlogOld=commlog.Copy();
			Assert.IsFalse(B.Commlogs.Update(commlog,commlogOld),"nothing differs");
			commlog.CommReferralBehavior=B.EnumCommReferralBehavior.Hidden;
			_kit.TakeRequests();
			Assert.IsTrue(B.Commlogs.Update(commlog,commlogOld));
			_kit.AssertBody("{'CommReferralBehavior':'Hidden'}");
			_kit.TakeRequests();
			B.Commlogs.Delete(commlog);
			_kit.AssertRequests("GET /commlogs/901","DELETE /commlogs/901");
			B.Commlogs.Delete(commlog);//gone already
		}

		[TestMethod]
		public void AnEntryOfAText_IsNotDeleted_InTheProgramsWords() {
			B.Commlog commlog=StoredCommlog();
			_kit.Api.RefusalNext=new FakeSetupListsApi.Refusal(409,"text_message","A text is linked");
			Assert.AreEqual("Not allowed to delete a commlog attached to a text message.",Assert.ThrowsExactly<ApiException>(() => B.Commlogs.Delete(commlog)).Message);
		}

		[TestMethod]
		public void Writers_ThatWouldWriteBesideTheApi_Stop() {
			Assert.ThrowsExactly<InvalidOperationException>(() => B.Commlogs.Insert(NewCommlog()));
			Assert.ThrowsExactly<InvalidOperationException>(() => B.Commlogs.InsertForRecallOrReactivation(5,B.CommItemMode.Mail,0,0));
			Assert.ThrowsExactly<InvalidOperationException>(() => B.Referrals.MergeReferrals(1,2));
		}
		#endregion Referrals, deletes
	}
}
