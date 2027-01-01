// CLOSING-READS: windows with a patient's record that ask the server while they are filled. Without an answer the window says so and closes: left open half filled, its Save took the boxes that were never filled for
// what the user wanted, an empty note for example. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Email;
using OpenPmsDentalBusiness.Api.Rows;
using B=OpenPmsDentalBusiness;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class HalfFilledPatientWindowTests {
		private TasksKit _kit=null!;

		[TestInitialize]
		public void TestInitialize() {
			_kit=new TasksKit();
			ApiRouting.FuncIsReadRoutedOverride=x => x==ApiArea.Patients || x==ApiArea.TasksCommlog || x==ApiArea.Images;
			_kit.Server.FuncRaw=x => new FakeRawAnswer { Status=503,ContentType="application/problem+json",
				Body=System.Text.Encoding.UTF8.GetBytes("{\"type\":\"about:blank\",\"title\":\"The database cannot be reached\",\"status\":503}") };
		}

		[TestCleanup]
		public void TestCleanup() {
			ApiRouting.FuncIsReadRoutedOverride=null;
			ApiEmail.FuncGetSessionOverride=null;
			EmailSaveL.ActionShowOverride=null;
			_kit.Dispose();
		}

		///<summary>funcShow opens the window as the program does, and comes back when it is closed: false without Save.</summary>
		private void AssertSaysSoAndCloses(Func<Form,bool> funcShow) {
			ApiSendAsyncTests.RunInWindow(form => {
				Assert.IsFalse(funcShow(form));
				return System.Threading.Tasks.Task.CompletedTask;
			});
			Assert.HasCount(1,_kit.ListShown,string.Join(" | ",_kit.ListShown));
			Assert.AreEqual("",string.Join(" | ",_kit.Server.GetRequests().Where(x => x.Method!="GET").Select(x => x.Method+" "+x.PathAndQuery)));
		}

		[TestMethod]
		[Timeout(120000)]
		public void ACommlog_WhosePatientCannotBeRead() {
			AssertSaysSoAndCloses(form => new FrmCommItem(new B.Commlog { CommlogNum=12,PatNum=6,UserNum=TasksKit.UserNumMe,CommDateTime=new DateTime(2026,9,1),Note="Sample note" }).ShowDialog());
		}

		///<summary>Kept on this computer when the program was closed, and offered at the next sign-in. The patient's name can still be read for the question, and the window has no answer any more: nobody saw the text, so
		///nobody is asked whether to throw it away.</summary>
		[TestMethod]
		[Timeout(120000)]
		public void AKeptCommlog_WhosePatientCannotBeRead_StaysKept() {
			Func<RecordedRequest,FakeRawAnswer?> funcAway=_kit.Server.FuncRaw!;
			_kit.Server.FuncRaw=null;
			_kit.Api.Documents["/patients/6"]=ApiRowValues.ToJson(ApiRowTables.Get<B.Patient>(),new B.Patient { PatNum=6,LName="Sampleton",FName="Alex",Birthdate=new DateTime(1980,3,4) });
			B.CommlogsKept commlogsKept=B.CommlogsKept.ForCurrentUser();
			Assert.IsTrue(commlogsKept.Keep(new B.Commlog { PatNum=6,UserNum=TasksKit.UserNumMe,CommDateTime=new DateTime(2026,9,1,9,0,0),Note="Typed before the shutdown" }));
			List<string> listAsked=new List<string>();
			CommlogL.FuncAskOverride=text => {
				listAsked.Add(text);
				_kit.Server.FuncRaw=funcAway;
				Application.DoEvents();//as a message box: what this click was told of the patient is forgotten
				return true;//to both: it opens the entry, and would throw it away
			};
			List<string> listMessages;
			try {
				listMessages=BPROCTests.WindowRig.Run(() => CommlogL.Offer(commlogsKept,commlogsKept.GetAll()));//closes what stays open, and names it
			}
			finally {
				CommlogL.FuncAskOverride=null;
			}
			Assert.AreEqual("",string.Join(" | ",listMessages));
			Assert.HasCount(1,listAsked,string.Join(" | ",listAsked));
			StringAssert.Contains(listAsked[0],"Sampleton");
			Assert.HasCount(2,_kit.ListShown,string.Join(" | ",_kit.ListShown));
			StringAssert.StartsWith(_kit.ListShown[1],"The commlog could not be opened. It stays kept");
			Assert.AreEqual("Typed before the shutdown",commlogsKept.GetAll().Single().Note);
		}

		///<summary>isMailRouted: the draft itself is asked for first, and that has no answer either. It is said once.</summary>
		[TestMethod]
		[Timeout(120000)]
		[DataRow(false,false)]
		[DataRow(true,false)]
		[DataRow(false,true)]
		[DataRow(true,true)]
		public void AnEmail_WhosePatientCannotBeRead(bool isModal,bool isMailRouted) {
			if(isMailRouted) {
				ApiRouting.FuncIsRoutedOverride=x => x==ApiArea.TasksCommlog || x==ApiArea.Email;
				ApiSession apiSession=ApiRows.FuncGetSessionOverride!();
				ApiEmail.FuncGetSessionOverride=() => apiSession;
				EmailSaveL.ActionShowOverride=_kit.ListShown.Add;
			}
			AssertSaysSoAndCloses(form => {
				using FormEmailMessageEdit formEmailMessageEdit=new FormEmailMessageEdit(new B.EmailMessage { EmailMessageNum=8,PatNum=6,Subject="Sample",BodyText="Sample text",
					SentOrReceived=B.EmailSentOrReceived.Neither },new B.EmailAddress { EmailAddressNum=2,SenderAddress="office@example.com" }) { ShowInTaskbar=false };
				if(isModal) {
					return formEmailMessageEdit.ShowDialog(form)==DialogResult.OK;
				}
				formEmailMessageEdit.Show(form);
				Application.DoEvents();
				Assert.IsFalse(formEmailMessageEdit.Visible);
				return formEmailMessageEdit.DialogResult==DialogResult.OK;
			});
		}

		[TestMethod]
		[Timeout(120000)]
		public void APopup_WhosePatientCannotBeRead() {
			AssertSaysSoAndCloses(form => new FrmPopupEdit { PopupCur=new B.Popup { PopupNum=3,PatNum=6,UserNum=TasksKit.UserNumMe,Description="Sample popup" } }.ShowDialog());
		}

		///<summary>A field for a minor's guardian: how old the patient is has to be known before the form is laid out.</summary>
		[TestMethod]
		[Timeout(120000)]
		public void AnEForm_WhosePatientCannotBeRead() {
			AssertSaysSoAndCloses(form => new FrmEFormFillEdit { EFormCur=new B.EForm { EFormNum=5,PatNum=6,Description="Sample form",DateTimeShown=new DateTime(2026,9,1),
				ListEFormFields=new List<B.EFormField> { new B.EFormField { EFormFieldNum=1,FieldType=B.EnumEFormFieldType.TextField,ValueLabel="Name",ValueString="Sample",
					ConditionalParent=B.EFormMinorRules.PatientIsMinor,ConditionalValue="X" } } } }.ShowDialog());
		}

		///<summary>Opened without the task's window behind it: whether the task is still there is asked first.</summary>
		[TestMethod]
		[Timeout(120000)]
		[DataRow(false)]
		[DataRow(true)]
		public void ATasksAttachment_WhoseTaskCannotBeRead(bool isModal) {
			AssertSaysSoAndCloses(form => {
				using FormTaskAttachmentEdit formTaskAttachmentEdit=new FormTaskAttachmentEdit(new B.Task { TaskNum=31 }) { ShowInTaskbar=false,
					TaskAttachmentCur=new B.TaskAttachment { TaskAttachmentNum=2,TaskNum=31,Description="Sample",TextValue="Sample text" } };
				if(isModal) {
					return formTaskAttachmentEdit.ShowDialog(form)==DialogResult.OK;
				}
				formTaskAttachmentEdit.Show(form);
				Application.DoEvents();
				Assert.IsFalse(formTaskAttachmentEdit.Visible);
				return formTaskAttachmentEdit.DialogResult==DialogResult.OK;
			});
		}

		///<summary>The program logs the user off while the window's message stands there: it takes the window away, and when the message has gone, the window's Load goes on. It closed itself once more, which ended in an
		///exception that everybody saw at the log-on window.</summary>
		[TestMethod]
		[Timeout(120000)]
		[DataRow(false,false)]
		[DataRow(false,true)]
		[DataRow(true,false)]
		[DataRow(true,true)]
		public void AWindowThatTheLogOffTakesAwayBehindItsMessage_IsNotClosedAgain(bool isModal,bool isDisposed) {
			List<Exception> listSaid=new List<Exception>();
			AssertSaysSoAndCloses(form => {
				Application.ThreadException+=(sender,e) => listSaid.Add(e.Exception);//of this thread, which ends with the test
				using FormTaskAttachmentEdit formTaskAttachmentEdit=new FormTaskAttachmentEdit(new B.Task { TaskNum=31 }) { ShowInTaskbar=false,
					TaskAttachmentCur=new B.TaskAttachment { TaskAttachmentNum=2,TaskNum=31,Description="Sample",TextValue="Sample text" } };
				SetupListsL.ActionShowOverride=text => {
					_kit.ListShown.Add(text);
					if(isDisposed) {//as FormODBase.DisposeWindow, for one that doesn't close
						formTaskAttachmentEdit.Dispose();
						return;
					}
					formTaskAttachmentEdit.Close();
				};
				if(isModal) {
					formTaskAttachmentEdit.ShowDialog(form);
				}
				else {
					formTaskAttachmentEdit.Show(form);
				}
				Application.DoEvents();
				Assert.IsTrue(FormODBase.IsDisposedOrClosed(formTaskAttachmentEdit) && !formTaskAttachmentEdit.IsHandleCreated,"Gone from the screen. Visible stays true of a window that is disposed while it loads.");
				return formTaskAttachmentEdit.DialogResult==DialogResult.OK;
			});
			Assert.AreEqual("",string.Join(" | ",listSaid.Select(x => x.GetType().Name+": "+x.Message)));
		}

		///<summary>The signature is over the image's file.</summary>
		[TestMethod]
		[Timeout(120000)]
		public void AnImageToSign_WhoseFileCannotBeRead() {
			ApiRouting.FuncIsRoutedOverride=x => x==ApiArea.Images;
			B.ReplicationServers.FillCacheFromTable(B.Crud.ReplicationServerCrud.ListToTable(new List<B.ReplicationServer>()));
			B.Prefs.UpdateValueForKey(new B.Pref { PrefName=nameof(B.PrefName.AtoZfolderUsed),ValueString=((int)B.DataStorageType.LocalAtoZ).ToString() });
			B.GroupPermissions.FillCacheFromTable(B.Crud.GroupPermissionCrud.ListToTable(new[] { B.EnumPermType.ImageSignatureCreate,B.EnumPermType.SignedImageEdit }
				.Select((x,i) => new B.GroupPermission { GroupPermNum=i+1,UserGroupNum=3,PermType=x }).ToList(),"GroupPermission"));
			List<string> listMessages=BPROCTests.WindowRig.Run(() => Assert.IsFalse(new FrmDocSign(new B.Document { DocNum=9,PatNum=6,FileName="sample.jpg",Note="Sample note",Signature="" },
				new B.Patient { PatNum=6 }).ShowDialog()));//closes what stays open, and names it
			Assert.AreEqual("",string.Join(" | ",listMessages));
			Assert.HasCount(1,_kit.ListShown,string.Join(" | ",_kit.ListShown));
			Assert.IsTrue(_kit.Server.GetRequests().TrueForAll(x => x.Method=="GET"));
		}
	}
}
