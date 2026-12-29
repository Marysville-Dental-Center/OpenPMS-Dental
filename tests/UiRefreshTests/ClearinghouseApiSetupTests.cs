// CH-AUTO (docs/specs/clearinghouse-automation-program.md, part B): Edit Clearinghouse for the OpenPMS API connection shows only what it uses.
// ISA02, ISA04, the delimiters with ISA16, Modem Port, Payors and the ERA list are hidden; the fixed values (ISA07, ISA08, GS03, ISA15, the
// format) are read-only; a clinic's edit of the connection is read-only as a whole and says one connection serves every clinic. Another
// clearinghouse keeps them all. The window is built, never shown; no database.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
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

		private static bool IsVisibleSet(Control control) {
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
	}
}
