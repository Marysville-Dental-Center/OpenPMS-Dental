// TEXT-LENGTHS (docs/specs/text-lengths.md, section 3): what a person sees of a text that is too long: the box takes no more, a paste says in one line that it did not fit,
// and Save names the box and leaves the window open with the text whole. The boxes on a window of their own, and the real windows over a scratch database, built
// and loaded, never shown. Synthetic rows only. The windows are inconclusive without a local MariaDB.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Windows.Forms;
using GroupNoteTests;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDentalBusiness;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class TextLimitWindowTests {
		private static readonly string _dbName=ScratchDb.NewName();
		private static string? _skipReason;
		private static string _folderTemp="";
		private static long _provNum;
		private static long _userNum;
		private readonly List<string> _listShown=new List<string>();

		#region Setup
		[ClassInitialize]
		public static void ClassInitialize(TestContext testContext) {
			_skipReason=ScratchDb.GetSkipReason();
			if(_skipReason!=null) {
				return;
			}
			if(!Prefs.DictIsNull()) {
				Prefs.ClearCache();//the tests without a database may have filled it with a few values
			}
			_folderTemp=System.IO.Directory.CreateTempSubdirectory("OpmsTextLimits").FullName;
			LocalWindowSizes.PathOverride=System.IO.Path.Combine(_folderTemp,"WindowSizes.txt");//not this computer's own
			ScratchDb.Create(_dbName);
			_provNum=OpenPmsDentalBusiness.Crud.ProviderCrud.Insert(new Provider { Abbr="TLA",LName="Example",FName="Alex",Suffix="DDS",ItemOrder=90 });
			long userGroupNum=OpenPmsDentalBusiness.Crud.UserGroupCrud.Insert(new UserGroup { Description="Text limits" });
			foreach(EnumPermType enumPermType in new[] { EnumPermType.RxEdit,EnumPermType.RxCreate,EnumPermType.ReferralAdd,EnumPermType.ReferralEdit,EnumPermType.PatMedicationListEdit }) {
				OpenPmsDentalBusiness.Crud.GroupPermissionCrud.Insert(new GroupPermission { UserGroupNum=userGroupNum,PermType=enumPermType });
			}
			_userNum=OpenPmsDentalBusiness.Crud.UserodCrud.Insert(new Userod { UserName="TextLimits" });
			OpenPmsDentalBusiness.Crud.UserGroupAttachCrud.Insert(new UserGroupAttach { UserNum=_userNum,UserGroupNum=userGroupNum });
			Cache.Refresh(InvalidType.AllLocal);
		}

		[ClassCleanup]
		public static void ClassCleanup() {
			if(_skipReason==null) {
				ScratchDb.Drop(_dbName);
				LocalWindowSizes.PathOverride=null;
				System.IO.Directory.Delete(_folderTemp,recursive:true);
			}
			Prefs.ClearCache();//the other tests of this assembly have no database
			Security.CurUser=null;
		}

		[TestInitialize]
		public void TestInitialize() {
			TextLimits.ActionShowOverride=_listShown.Add;
		}

		[TestCleanup]
		public void TestCleanup() {
			TextLimits.ActionShowOverride=null;
			TextLimits.FuncGetClipboardOverride=null;
		}

		private static void RunDb(Action action) {
			if(_skipReason!=null) {
				Assert.Inconclusive(_skipReason);
			}
			WpfGalleryKit.RunSta(() => {
				ScratchDb.Connect(_dbName);
				Security.CurUser=Userods.GetFirstOrDefault(x => x.UserNum==_userNum);
				action();
			});
		}

		private static T Load<T>(T form) where T:Form {
			Assert.AreNotEqual(IntPtr.Zero,form.Handle);
			foreach(Control control in GetAll(form)) {
				Assert.AreNotEqual(IntPtr.Zero,control.Handle);
			}
			typeof(T).GetMethod(typeof(T).Name+"_Load",BindingFlags.Instance|BindingFlags.NonPublic)!.Invoke(form,new object[] { form,EventArgs.Empty });
			return form;
		}

		private static IEnumerable<Control> GetAll(Control control) {
			return control.Controls.Cast<Control>().SelectMany(x => GetAll(x).Prepend(x));
		}

		private static object? Call(object window,string method,params object[] arrayArgs) {
			return window.GetType().GetMethod(method,BindingFlags.Instance|BindingFlags.NonPublic)!.Invoke(window,arrayArgs);
		}

		private static T Get<T>(object window,string field) {
			return (T)window.GetType().GetField(field,BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public)!.GetValue(window)!;
		}

		private static Patient NewPatient() {
			return Patients.GetPat(OpenPmsDentalBusiness.Crud.PatientCrud.Insert(new Patient { LName="Sample",FName="Jane",PatStatus=PatientStatus.Patient,PriProv=_provNum,
				Birthdate=new DateTime(1980,1,1) }));
		}
		#endregion Setup

		#region The boxes
		///<summary>Both kinds of box, by the paste message; a RichTextBox's Ctrl+V comes without one.</summary>
		[TestMethod]
		public void Paste_TooLong_KeepsWhatFits_AndSaysSoOnce() {
			WpfGalleryKit.RunSta(() => {
				foreach(TextBoxBase textBox in new TextBoxBase[] { new TextBox { Multiline=true },new RichTextBox() }) {
					_listShown.Clear();
					using Form form=new Form();
					form.Controls.Add(textBox);
					Assert.AreNotEqual(IntPtr.Zero,textBox.Handle);
					new TextLimits().Set(textBox,new ColumnWidth("example","Ten",10,isBytes:false),"Example");
					Assert.AreEqual(10,textBox.MaxLength);
					textBox.Text="abcd";
					textBox.Select(1,2);
					TextLimits.FuncGetClipboardOverride=() => "0123456789";
					textBox.Paste();
					Assert.AreEqual("a01234567d",textBox.Text,textBox.GetType().Name+": in place of the selected text, and the rest of the box stays");
					Assert.AreEqual(1,_listShown.Count,string.Join("|",_listShown));
					StringAssert.Contains(_listShown[0],"10 characters");
					if(textBox is RichTextBox) {
						textBox.Text="abcdefgh";
						textBox.Select(8,0);
						KeyEventArgs keyEventArgs=new KeyEventArgs(Keys.Control|Keys.V);
						typeof(Control).GetMethod("OnKeyDown",BindingFlags.Instance|BindingFlags.NonPublic)!.Invoke(textBox,new object[] { keyEventArgs });
						Assert.AreEqual("abcdefgh01",textBox.Text);
						Assert.IsTrue(keyEventArgs.Handled && keyEventArgs.SuppressKeyPress);
						Assert.AreEqual(2,_listShown.Count);
					}
				}
			});
		}

		///<summary>A box that takes less on purpose keeps its own limit.</summary>
		[TestMethod]
		public void ABoxsOwnShorterLimit_Stays() {
			WpfGalleryKit.RunSta(() => {
				using TextBox textBox=new TextBox { MaxLength=5 };
				new TextLimits().Set(textBox,new ColumnWidth("example","Ten",10,isBytes:false),"Example");
				Assert.AreEqual(5,textBox.MaxLength);
				WpfControls.UI.TextBox textBoxWpf=new WpfControls.UI.TextBox { MaxLength=12 };
				new TextLimits().Set(textBoxWpf,new ColumnWidth("example","Ten",10,isBytes:false),"Example");
				Assert.AreEqual(10,textBoxWpf.MaxLength);
			});
		}

		[TestMethod]
		public void Paste_ThatFits_IsTheBoxsOwn() {
			WpfGalleryKit.RunSta(() => {
				using Form form=new Form();
				TextBox textBox=new TextBox();
				form.Controls.Add(textBox);
				Assert.AreNotEqual(IntPtr.Zero,textBox.Handle);
				new TextLimits().Set(textBox,new ColumnWidth("example","Ten",10,isBytes:false),"Example");
				int count=0;
				TextLimits.FuncGetClipboardOverride=() => {
					count++;
					return "";
				};
				textBox.Paste();//what is on this computer's clipboard is not looked at
				Assert.AreEqual(1,count);
				Assert.AreEqual(0,_listShown.Count);
			});
		}

		///<summary>An auto note goes past the box's limit; a note's column counts bytes. The name is the label's.</summary>
		[TestMethod]
		public void Save_FindsWhatTheProgramPutIntoABox() {
			WpfGalleryKit.RunSta(() => {
				using Form form=new Form();
				TextBox textBox=new TextBox { Left=100,Top=10,Width=100,Name="textDirections" };
				RichTextBox richTextBox=new RichTextBox { Left=100,Top=40,Width=100,Name="textAnything" };
				form.Controls.AddRange(new Control[] { textBox,richTextBox,new Label { Text="&Sig (as printed):",Left=20,Top=10,Width=78,Height=20 } });
				TextLimits textLimits=new TextLimits();
				textLimits.Set(textBox,new ColumnWidth("example","Ten",10,isBytes:false));
				textLimits.Set(richTextBox,new ColumnWidth("example","Bytes",12,isBytes:true));
				textBox.Text="0123456789";
				richTextBox.Text="éééééé";
				Assert.IsFalse(textLimits.IsTooLong());
				Assert.AreEqual(0,_listShown.Count);
				textBox.Text="0123456789xyz";
				Assert.IsTrue(textLimits.IsTooLong());
				Assert.AreEqual("\"Sig\" is too long to save: it can have 10 characters and has 13. Please shorten it.",_listShown.Single());
				Assert.AreEqual("0123456789xyz",textBox.Text);
				textBox.Text="";
				richTextBox.Text="ééééééé";
				Assert.IsTrue(textLimits.IsTooLong());
				Assert.AreEqual("\"Anything\" is too long to save: it can have 6 characters and has 7. Please shorten it.",_listShown.Last(),"said in characters");
			});
		}
		#endregion The boxes

		#region The windows
		///<summary>The end of the directions was lost in the chart, and the printed prescription had it.</summary>
		[TestMethod]
		public void Prescription_WithDirectionsTooLong_IsNotSaved_AndTheTextStays() {
			RunDb(() => {
				Patient patient=NewPatient();
				RxPat rxPat=new RxPat { PatNum=patient.PatNum,RxDate=DateTime.Today,Drug="Example 500 mg",Sig="Take 1 daily",Disp="10",Refills="0",Notes="",ProvNum=_provNum };
				rxPat.RxNum=RxPats.Insert(rxPat);
				using FormRxEdit formRxEdit=Load(new FormRxEdit(patient,RxPats.GetRx(rxPat.RxNum)));
				TextBox textSig=Get<TextBox>(formRxEdit,"textSig");
				Assert.AreEqual(255,textSig.MaxLength);
				Assert.AreEqual(30,Get<TextBox>(formRxEdit,"textRefills").MaxLength);
				string directions=string.Concat(Enumerable.Repeat("take one ",30));
				textSig.Text=directions;//as the program puts a text there
				Assert.AreEqual(false,Call(formRxEdit,"SaveRx"));
				StringAssert.StartsWith(_listShown.Single(),"\"Sig\" is too long to save: it can have 255 characters and has 270");
				Assert.AreEqual(directions,textSig.Text);
				Assert.AreEqual("Take 1 daily",RxPats.GetRx(rxPat.RxNum).Sig);
				textSig.Text=directions.Substring(0,255);
				Assert.AreEqual(true,Call(formRxEdit,"SaveRx"));
				Assert.AreEqual(directions.Substring(0,255),RxPats.GetRx(rxPat.RxNum).Sig);
			});
		}

		[TestMethod]
		public void UrgentMedicalNote_TooLong_IsNotSaved() {
			RunDb(() => {
				Patient patient=NewPatient();
				using FormMedical formMedical=Load(new FormMedical(PatientNotes.Refresh(patient.PatNum,patient.Guarantor),patient));
				ODtextBox textMedUrgNote=Get<ODtextBox>(formMedical,"textMedUrgNote");
				textMedUrgNote.Text=new string('x',256);
				Call(formMedical,"butSave_Click",formMedical,EventArgs.Empty);
				StringAssert.Contains(_listShown.Single(),"it can have 255 characters and has 256");
				Assert.AreEqual(DialogResult.None,formMedical.DialogResult);
				Assert.AreEqual("",Patients.GetPat(patient.PatNum).MedUrgNote);
			});
		}

		///<summary>Eleven characters with the dashes, nine in the column: the last two digits were lost.</summary>
		[TestMethod]
		public void ReferralSsn_WithDashes_KeepsItsNineDigits() {
			Assert.AreEqual("123456789",Referrals.GetSsnToStore("123-45-6789"));
			Assert.AreEqual("123456789",Referrals.GetSsnToStore(" 12-3456789 "));
			Assert.AreEqual("900126789",Referrals.GetSsnToStore("900.12.6789"));
			Assert.AreEqual("12-345",Referrals.GetSsnToStore("12-345"),"not nine digits: as it was typed");
			Referral referral=new Referral { ST="Texas",Zip="12345-6789-1",SSN="123-45-6789",Phone2=new string('5',40) };
			Referrals.FitFromPatient(referral);
			Assert.AreEqual("Te|12345-6789|123456789|"+new string('5',30),referral.ST+"|"+referral.Zip+"|"+referral.SSN+"|"+referral.Phone2);
			foreach((string ssn,string ssnReferral) in new[] { ("000-12-3456","000123456"),("000.12.3456","000123456"),(" SSN 000 12 3456","000123456"),("12345678901","123456789"),("12-34","12-34"),("",""),("AB12345678","AB1234567") }) {
				referral=new Referral { SSN=ssn };
				Referrals.FitFromPatient(referral);
				Assert.AreEqual(ssnReferral,referral.SSN,ssn);
			}
			RunDb(() => {
				FrmReferralEdit frmReferralEdit=new FrmReferralEdit(new Referral()) { IsNew=true };
				Assert.AreEqual(11,Get<WpfControls.UI.TextBox>(frmReferralEdit,"textSSN").MaxLength);
				Assert.AreEqual(2,Get<WpfControls.UI.TextBox>(frmReferralEdit,"textST").MaxLength);
			});
		}

		///<summary>43 codes: the last one was stored as a part of a code.</summary>
		[TestMethod]
		public void RecallType_WithTooManyProcedures_IsNotSaved() {
			RunDb(() => {
				RecallType recallType=new RecallType { Description="Example",TimePattern="",Procedures=string.Join(",",Enumerable.Range(100,43).Select(x => "D0"+x)) };
				using FormRecallTypeEdit formRecallTypeEdit=Load(new FormRecallTypeEdit { RecallTypeCur=recallType });
				Call(formRecallTypeEdit,"butSave_Click",formRecallTypeEdit,EventArgs.Empty);
				StringAssert.StartsWith(_listShown.Single(),"\"Procedures\" is too long to save");
				Assert.AreEqual(DialogResult.None,formRecallTypeEdit.DialogResult);
			});
		}
		#endregion The windows
	}
}
