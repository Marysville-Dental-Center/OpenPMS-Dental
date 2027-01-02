// CH-AUTO (docs/specs/clearinghouse-automation-program.md, part B): Edit Clearinghouse for the OpenPMS API connection shows only what it uses.
// ISA02, ISA04, the delimiters with ISA16, Modem Port, Payors and the ERA list are hidden; the fixed values (ISA07, ISA08, GS03, ISA15, the
// format) are read-only; a clinic's edit of the connection is read-only as a whole and says one connection serves every clinic. Another
// clearinghouse keeps them all. The window is built, never shown; no database. With OPMS_CLEARINGHOUSE_GALLERY the window with a stored password is
// drawn into its folders before (read from the database) and after (read through the OpenPMS API). Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Windows.Forms;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api.InsuranceSetup;
using OpenPmsDentalBusiness.Eclaims;
using UiRefreshTests.Scan;

namespace UiRefreshTests {
	[TestClass]
	public class ClearinghouseApiSetupTests {
		private const BindingFlags FLAGS=BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public;
		///<summary>Control.STATE_VISIBLE: the control's own visible flag (Control.Visible also needs every parent shown).</summary>
		private const int STATE_VISIBLE=0x2;
		private static readonly MethodInfo _methodGetState=typeof(Control).GetMethods(BindingFlags.Instance|BindingFlags.NonPublic)
			.Single(x => x.Name=="GetState" && x.GetParameters().Length==1
				&& (x.GetParameters()[0].ParameterType==typeof(int) || x.GetParameters()[0].ParameterType.IsEnum));
		private static readonly string[] _arrayHidden=new[] { "textISA02","label32","textISA04","label28","groupBox3","textModemPort","label13",
			"textPayors","label1","listBoxEraBehavior" };
		private static readonly string[] _arrayFixed=new[] { "textISA07","textISA08","textGS03","textISA15" };

		internal static bool IsVisibleSet(Control control) {
			Type typeParameter=_methodGetState.GetParameters()[0].ParameterType;
			object flag=typeParameter.IsEnum ? Enum.ToObject(typeParameter,STATE_VISIBLE) : STATE_VISIBLE;
			return (bool)_methodGetState.Invoke(control,new[] { flag })!;
		}

		private static Control Get(Form form,string name) {
			return (Control)(form.GetType().GetField(name,FLAGS)?.GetValue(form) ?? throw new MissingFieldException(form.GetType().Name,name));
		}

		///<summary>Edit Clearinghouse for clinicNum with the connection shown (isOpenPmsApi) or another one; actionCheck reads it.</summary>
		private static void Check(long clinicNum,bool isOpenPmsApi,Action<FormClearinghouseEdit> actionCheck) {
			StaRunner.Run(() => {
				NoDatabaseGuard.Install();
				using FormClearinghouseEdit form=new FormClearinghouseEdit();
				form.ClinicNum=clinicNum;
				form.GetType().GetMethod("MakeLabelApiConnection",FLAGS)!.Invoke(form,null);
				form.GetType().GetMethod("ShowOpenPmsApi",FLAGS)!.Invoke(form,new object[] { isOpenPmsApi,
					OpenPmsApiClearinghouse.GetConnectionText("pms.example.com:8443") });
				actionCheck(form);
			});
		}

		[TestMethod]
		public void OpenPmsApi_HidesWhatItDoesNotUse_AndLocksItsFixedValues() {
			Check(0,true,form => {
				foreach(string name in _arrayHidden) {
					Assert.IsFalse(IsVisibleSet(Get(form,name)),name+" is hidden for the OpenPMS API connection.");
				}
				foreach(string name in _arrayFixed) {
					Assert.IsTrue(((TextBox)Get(form,name)).ReadOnly,name+" is read-only: the connection fixes it.");
					Assert.IsTrue(IsVisibleSet(Get(form,name)),name+" is still shown.");
				}
				Assert.IsFalse(Get(form,"comboFormat").Enabled,"The format is the connection's.");
				Assert.IsFalse(((TextBox)Get(form,"textISA05")).ReadOnly,"The sender's qualifier stays the practice's.");
				Assert.IsTrue(Get(form,"butSave").Enabled);
				Assert.IsTrue(Get(form,"groupBox2").Enabled,"The sender is edited at headquarters.");
				Assert.IsFalse(Get(form,"_labelApiConnection").Text.Contains(OpenPmsApiClearinghouse.MessageOneConnectionForClinics));
			});
		}

		[TestMethod]
		public void OpenPmsApi_AClinicsEdit_IsReadOnly() {
			Check(5,true,form => {
				Assert.IsFalse(Get(form,"butSave").Enabled,"A clinic cannot override the one connection.");
				Assert.IsFalse(Get(form,"groupBox2").Enabled);
				StringAssert.Contains(Get(form,"_labelApiConnection").Text,OpenPmsApiClearinghouse.MessageOneConnectionForClinics);
			});
		}

		[TestMethod]
		public void AnotherClearinghouse_KeepsEveryField() {
			Check(0,false,form => {
				foreach(string name in _arrayHidden) {
					Assert.IsTrue(IsVisibleSet(Get(form,name)),name+" is shown for another clearinghouse.");
				}
				foreach(string name in _arrayFixed) {
					Assert.IsFalse(((TextBox)Get(form,name)).ReadOnly,name+" is editable for another clearinghouse.");
				}
				Assert.IsTrue(Get(form,"comboFormat").Enabled);
				Assert.IsTrue(Get(form,"butSave").Enabled);
			});
			Check(5,false,form => {
				Assert.IsTrue(((TextBox)Get(form,"textISA08")).ReadOnly,"A clinic's edit keeps Open PMS's rule: the shared fields are read-only.");
				Assert.IsTrue(Get(form,"butSave").Enabled,"A clinic saves its own fields of another clearinghouse.");
			});
		}

		///<summary>READS-SETUP: with the rows read through the OpenPMS API, which tells no password, the window says beside the box what is stored. clinicNum 1 has its own, 2 has none.</summary>
		[TestMethod]
		[DataRow(0L,"Saved. Blank keeps it.",true)]
		[DataRow(1L,"Saved. Blank keeps it.",true)]
		[DataRow(2L,"The practice's is used.",false)]
		public void APasswordThatIsNotTold_IsSaidBesideTheBox(long clinicNum,string text,bool canClear) {
			Check(clinicNum,false,form => {
				Clearinghouse MakeRow(long clinicNumRow,string password) => new Clearinghouse { ClinicNum=clinicNumRow,HqClearinghouseNum=14,Password=password };
				form.ClearinghouseHq=MakeRow(0,ClearinghouseCalls.PasswordNotTold);
				form.ClearinghouseHqOld=form.ClearinghouseHq.Copy();
				form.ListClearinghousesClin=new List<Clearinghouse> { MakeRow(1,ClearinghouseCalls.PasswordNotTold) };
				form.ListClearinghousesClinOld=form.ListClearinghousesClin.ConvertAll(x => x.Copy());
				form.GetType().GetMethod("MakePasswordStored",FLAGS)!.Invoke(form,null);
				form.GetType().GetMethod("FillPasswordStored",FLAGS)!.Invoke(form,null);
				Control label=Get(form,"_labelPasswordStored");
				Control but=Get(form,"_butClearPassword");
				Assert.AreEqual((text,canClear),(label.Text,but.Enabled));
				Assert.IsTrue(label.Left>=but.Right && but.Left>=Get(form,"textPassword").Right && label.Right<=Get(form,"label2").Left,"Between the password and the next field.");
				int width=TextRenderer.MeasureText(label.Text,label.Font).Width;
				Assert.IsTrue(width<=label.Width,"\""+label.Text+"\" needs "+width+" of "+label.Width);
				if(!canClear) {
					return;
				}
				typeof(Control).GetMethod("OnClick",FLAGS)!.Invoke(but,new object[] { EventArgs.Empty });
				Assert.AreEqual(("Cleared when you save.",false),(label.Text,but.Enabled));
				form.GetType().GetMethod("ShowOpenPmsApi",FLAGS)!.Invoke(form,new object[] { true,"" });
				Assert.IsFalse(IsVisibleSet(label) || IsVisibleSet(but),"The OpenPMS API connection has no password.");
			});
		}

		///<summary>READS-SETUP: ISA02, ISA04 and the location ID, of which the OpenPMS API can say only that they are stored: the empty box says so, and the Delete key in it takes away what is stored.</summary>
		[TestMethod]
		public void ABoxOfWhatIsNotTold_SaysThatItIsStored_AndTheDeleteKeyTakesItAway() {
			const string MARK=ClearinghouseCalls.PasswordNotTold;
			Check(0,false,form => {
				form.GetType().GetMethod("MakeNotToldBoxes",FLAGS)!.Invoke(form,null);
				TextBox textBox=(TextBox)Get(form,"textLocationID");
				object box=form.GetType().GetField("_boxLocationID",FLAGS)!.GetValue(form)!;
				void Fill(string value,string rowOld,string rowShown,string? practice) => box.GetType().GetMethod("Fill")!.Invoke(box,new object?[] { value,rowOld,rowShown,practice });
				string GetEntered(string rowOld,string? practice) => (string)box.GetType().GetMethod("GetEntered")!.Invoke(box,new object?[] { rowOld,practice,practice!=null })!;
				void Press(Keys keys) => typeof(Control).GetMethod("OnKeyDown",FLAGS)!.Invoke(textBox,new object[] { new KeyEventArgs(keys) });
				//The practice's own
				Fill(MARK,MARK,MARK,null);
				Assert.AreEqual(("","(set)",MARK),(textBox.Text,textBox.PlaceholderText,GetEntered(MARK,null)),"Blank keeps it.");
				Press(Keys.Tab);
				textBox.Text="S";
				Press(Keys.Back);//corrects what is being typed
				Assert.AreEqual("(set)",textBox.PlaceholderText);
				textBox.Text="";
				Press(Keys.Delete);
				Assert.AreEqual(("(cleared)",""),(textBox.PlaceholderText,GetEntered(MARK,null)));
				textBox.Text="Sample-2";
				Assert.AreEqual("Sample-2",GetEntered(MARK,null));
				//Shown again after another clinic was looked at
				Fill("",MARK,"",null);
				Assert.AreEqual("(cleared)",textBox.PlaceholderText);
				//A clinic that has none of its own
				Fill(MARK,"","",MARK);
				Press(Keys.Delete);
				Assert.AreEqual(("","(the practice's)",""),(textBox.Text,textBox.PlaceholderText,GetEntered("",MARK)));
				//Nobody changes it who may only look
				Fill(MARK,MARK,MARK,null);
				textBox.ReadOnly=true;
				Press(Keys.Delete);
				Assert.AreEqual(("(set)",MARK),(textBox.PlaceholderText,GetEntered(MARK,null)));
				textBox.ReadOnly=false;
				//Told, as from the database: an ordinary box
				Fill("Sample-1","Sample-1","Sample-1",null);
				Assert.AreEqual(("Sample-1",""),(textBox.Text,textBox.PlaceholderText));
				textBox.Text="";
				Press(Keys.Delete);
				Assert.AreEqual(("",""),(textBox.PlaceholderText,GetEntered("Sample-1",null)));
			});
		}

		[TestMethod]
		[DataRow(1f,false)]
		[DataRow(1f,true)]
		[DataRow(1.5f,false)]
		[DataRow(1.5f,true)]
		public void TheLineBesideThePassword_IsReadWhole(float scale,bool isRead) {
			StaRunner.Run(() => {
				NoDatabaseGuard.Install();
				FitGallery.SetGalleryFont("program");
				using BuiltWindow builtWindow=WindowBuilder.Build(new ScanType { Type=typeof(FormClearinghouseEdit),Assembly="OpenPmsDental",WindowKey=ChApiGallery.WINDOW,Kind=BuildKind.LayoutManagerWindow });
				Control root=builtWindow.Root;
				if(scale!=1f) {
					builtWindow.LayOutAt(scale);
				}
				FormClearinghouseEdit form=(FormClearinghouseEdit)(root as Form ?? root.FindForm()!);
				form.ClearinghouseHq=new Clearinghouse { HqClearinghouseNum=14,Password=isRead ? ClearinghouseCalls.PasswordNotTold : "Synthetic-1" };
				form.ClearinghouseHqOld=form.ClearinghouseHq.Copy();
				form.ListClearinghousesClin=new List<Clearinghouse>();
				form.ListClearinghousesClinOld=new List<Clearinghouse>();
				foreach((string name,string text) in new[] { ("textDescription","Example Clearinghouse"),("textISA02",""),("textISA04",""),("textISA05","ZZ"),("textISA07","ZZ"),("textISA08","EXAMPLE"),
					("textGS03","EXAMPLE"),("textISA15","P"),("textLoginID","example-office"),("textPassword",ClearinghouseCalls.GetPasswordShown(form.ClearinghouseHq.Password)),("textLocationID",""),
					("textExportPath",@"C:\Claims\Export\"),("textResponsePath",@"C:\Claims\Reports\"),("textClientProgram",""),("textModemPort","0"),("textPayors","") })
				{
					Get(form,name).Text=text;
				}
				if(isRead) {
					form.GetType().GetMethod("MakePasswordStored",FLAGS)!.Invoke(form,null);
					form.GetType().GetMethod("FillPasswordStored",FLAGS)!.Invoke(form,null);
				}
				FitGallery.SettleAfterHandles(builtWindow);
				if(scale!=1f) {
					GridStyleGallery.ScaleFontsAsWindowsDoes(root,scale);
				}
				DesignSheetWindows.CreateHandles(root);
				if(isRead) {
					Control label=Get(form,"_labelPasswordStored");
					Control but=Get(form,"_butClearPassword");
					Assert.AreEqual("Saved. Blank keeps it.",label.Text);
					Assert.AreEqual("",Get(form,"textPassword").Text);
					Assert.IsTrue(TextRenderer.MeasureText(label.Text,label.Font).Width<=label.Width,"\""+label.Text+"\" in "+label.Bounds);
					Assert.IsTrue(TextRenderer.MeasureText(but.Text,but.Font).Width<=but.Width && but.Left>=Get(form,"textPassword").Right && label.Left>=but.Right && label.Right<=Get(form,"label2").Left);
				}
				string? folder=Environment.GetEnvironmentVariable("OPMS_CLEARINGHOUSE_GALLERY");
				if(string.IsNullOrEmpty(folder)) {
					return;
				}
				folder=Path.Combine(folder,isRead ? "after" : "before");
				Directory.CreateDirectory(folder);
				using Bitmap bitmap=DesignSheetWindows.Capture(root,Rectangle.Empty);
				bitmap.Save(Path.Combine(folder,"edit-clearinghouse-"+(int)Math.Round(scale*100)+".png"),ImageFormat.Png);
			});
		}

		///<summary>A connection to Canada's claim networks: what its folder is for, a button to choose it, and no Use Claim Export Path, which changes nothing there. With OPMS_CANADA_GALLERY the window is drawn into its
		///folders before (without ShowCanada) and after.</summary>
		[TestMethod]
		[DataRow(1f,false)]
		[DataRow(1f,true)]
		[DataRow(1.5f,false)]
		[DataRow(1.5f,true)]
		public void ACanadianConnection_SaysWhatItsFolderIsFor(float scale,bool isAfter) {
			StaRunner.Run(() => {
				NoDatabaseGuard.Install();
				FitGallery.SetGalleryFont("program");
				using BuiltWindow builtWindow=WindowBuilder.Build(new ScanType { Type=typeof(FormClearinghouseEdit),Assembly="OpenPmsDental",WindowKey=ChApiGallery.WINDOW,Kind=BuildKind.LayoutManagerWindow });
				Control root=builtWindow.Root;
				if(scale!=1f) {
					builtWindow.LayOutAt(scale);
				}
				FormClearinghouseEdit form=(FormClearinghouseEdit)(root as Form ?? root.FindForm()!);
				foreach((string name,string text) in new[] { ("textDescription","ITRANS 2.0"),("textExportPath",@"C:\ccd\") }) {
					Get(form,name).Text=text;
				}
				foreach((string name,string text) in new[] { ("comboCommBridge","ITRANS2"),("comboFormat","Canadian") }) {
					OpenPmsDental.UI.ComboBox comboBox=(OpenPmsDental.UI.ComboBox)Get(form,name);
					comboBox.Items.Clear();
					comboBox.Items.Add(text,name=="comboCommBridge" ? (object)EclaimsCommBridge.ITRANS2 : ElectronicClaimFormat.Canadian);
					comboBox.SelectedIndex=0;
				}
				form.ClearinghouseCur=new Clearinghouse { IsEraDownloadAllowed=EraBehaviors.DownloadAndReceive };
				form.GetType().GetMethod("MakeCanadaControls",FLAGS)!.Invoke(form,null);
				form.GetType().GetMethod("FillListBoxEraBehavior",FLAGS)!.Invoke(form,null);
				Assert.AreEqual(3,((OpenPmsDental.UI.ListBox)Get(form,"listBoxEraBehavior")).Items.Count,"What is done with the EOBs.");
				form.GetType().GetMethod("ShowCanada",FLAGS)!.Invoke(form,new object[] { isAfter });
				Get(form,"textISA08").Text="Z9x";
				void ShowAsBefore() {//the window as it was: ISA08 among the X12 fields
					foreach(string name in new[] { "_labelSoftwareNumber","_textSoftwareNumber" }) {
						Get(form,name).Visible=false;
					}
					foreach(string name in new[] { "label5","textISA08","label21","label2","textLocationID" }) {
						Get(form,name).Visible=true;
					}
				}
				if(!isAfter) {
					ShowAsBefore();
				}
				Get(form,"groupDentalXChange").Visible=false;//as for every connection but DentalXChange's
				FitGallery.SettleAfterHandles(builtWindow);
				if(scale!=1f) {
					GridStyleGallery.ScaleFontsAsWindowsDoes(root,scale);
				}
				DesignSheetWindows.CreateHandles(root);
				Control label=Get(form,"_labelExportPathCanada");
				Control but=Get(form,"_butBrowseExportPath");
				Assert.AreEqual((!isAfter,isAfter,isAfter),(IsVisibleSet(Get(form,"checkIsClaimExportAllowed")),IsVisibleSet(but),IsVisibleSet(label)));
				Assert.AreEqual(Canadian.TextServiceFolder,label.Text);
				Size sizeText=TextRenderer.MeasureText(label.Text,label.Font,new Size(label.Width,int.MaxValue),TextFormatFlags.WordBreak);
				Assert.IsTrue(sizeText.Height<=label.Height && label.Right<=form.ClientSize.Width,sizeText+" in "+label.Bounds);
				Assert.AreEqual("",string.Join(", ",form.Controls.Cast<Control>().Where(x => x!=label && !x.Name.StartsWith("Panel",StringComparison.Ordinal) && IsVisibleSet(x) && x.Bounds.IntersectsWith(label.Bounds)).Select(x => x.Name)),"Nothing stands on the words.");
				Assert.IsTrue(TextRenderer.MeasureText(but.Text,but.Font).Width<=but.Width && but.Left>=Get(form,"textExportPath").Right && label.Left>=but.Right);
				Assert.IsTrue(Canadian.IsConnection(EclaimsCommBridge.ITRANS2) && Canadian.IsConnection(EclaimsCommBridge.Claimstream) && !Canadian.IsConnection(EclaimsCommBridge.ClaimConnect));
				Control labelNotCertified=Get(form,"_labelNotCertified");
				Assert.AreEqual((isAfter,CdaCertification.TextNotCertified),(IsVisibleSet(labelNotCertified),labelNotCertified.Text));
				sizeText=TextRenderer.MeasureText(labelNotCertified.Text,labelNotCertified.Font,new Size(labelNotCertified.Width,int.MaxValue),TextFormatFlags.WordBreak);
				Assert.IsTrue(sizeText.Height<=labelNotCertified.Height && labelNotCertified.Right<=form.ClientSize.Width,sizeText+" in "+labelNotCertified.Bounds);
				Assert.AreEqual("",string.Join(", ",form.Controls.Cast<Control>().Where(x => x!=labelNotCertified && !x.Name.StartsWith("Panel",StringComparison.Ordinal) && IsVisibleSet(x) && x.Bounds.IntersectsWith(labelNotCertified.Bounds)).Select(x => x.Name+" "+x.Bounds)),"The sentence on the certification lies over nothing.");
				Control labelNumber=Get(form,"_labelSoftwareNumber");
				TextBox textNumber=(TextBox)Get(form,"_textSoftwareNumber");
				Assert.AreEqual((isAfter,isAfter,!isAfter,!isAfter),(IsVisibleSet(labelNumber),IsVisibleSet(textNumber),IsVisibleSet(Get(form,"textISA08")),IsVisibleSet(Get(form,"textLocationID"))));
				Assert.AreEqual((CdaCertification.TextSoftwareNumberLabel,"Z9x"),(labelNumber.Text,textNumber.Text));
				Assert.IsTrue(TextRenderer.MeasureText(labelNumber.Text,labelNumber.Font).Width<=labelNumber.Width && textNumber.Left>=labelNumber.Right && textNumber.Right<=form.ClientSize.Width,labelNumber.Bounds+" "+textNumber.Bounds);
				Assert.AreEqual("",string.Join(", ",form.Controls.Cast<Control>().Where(x => x!=labelNumber && x!=textNumber && !x.Name.StartsWith("Panel",StringComparison.Ordinal) && IsVisibleSet(x)
					&& (x.Bounds.IntersectsWith(textNumber.Bounds) || isAfter && x.Bounds.IntersectsWith(labelNumber.Bounds))).Select(x => x.Name+" "+x.Bounds)),isAfter ? "The number lies over nothing." : "");
				textNumber.Text="A1b";
				Assert.AreEqual("A1b",Get(form,"textISA08").Text,"Saved from ISA08's own box.");
				Assert.IsTrue((bool)form.GetType().GetMethod("IsSoftwareNumberValid",FLAGS)!.Invoke(form,null)!);
				Assert.IsFalse(textNumber.ReadOnly);
				form.ClinicNum=1;
				form.GetType().GetMethod("ShowSoftwareNumber",FLAGS)!.Invoke(form,null);
				Assert.IsTrue(textNumber.ReadOnly,"A clinic's edit shows the practice's number.");
				form.ClinicNum=0;
				form.GetType().GetMethod("ShowSoftwareNumber",FLAGS)!.Invoke(form,null);
				form.GetType().GetMethod("ShowCanada",FLAGS)!.Invoke(form,new object[] { isAfter });
				if(!isAfter) {
					ShowAsBefore();
				}
				Assert.AreEqual(Get(form,"textExportPath").Font.SizeInPoints,textNumber.Font.SizeInPoints,0.01f,"Its text is as large as the other boxes'.");
				string? folder=Environment.GetEnvironmentVariable("OPMS_CANADA_GALLERY");
				if(string.IsNullOrEmpty(folder)) {
					return;
				}
				folder=Path.Combine(folder,isAfter ? "after" : "before");
				Directory.CreateDirectory(folder);
				using Bitmap bitmap=DesignSheetWindows.Capture(form.PanelClient,Rectangle.Empty);//without the frame, which the test's window hasn't got as the program's
				bitmap.Save(Path.Combine(folder,"edit-clearinghouse-canada-"+(int)Math.Round(scale*100)+".png"),ImageFormat.Png);
			});
		}
	}
}
