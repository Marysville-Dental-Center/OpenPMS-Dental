// PII-MASK (docs/specs/private-fields-on-screens.md): birth dates and Social Security numbers are masked on every screen for a user without the right; View shows one and writes its line;
// a window that opened with a mask saves the whole value; paper, files and what is stored are never masked, but for the number in Capitation Utilization. Outstanding Insurance Claims is the exception
// on the screen. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Data;
using System.Drawing;
using System.Drawing.Printing;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using System.Windows.Forms;
using DataConnectionBase;
using ForkMigrationTests;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.HL7;
using OpenPmsDentalBusiness.Api.PatientsArea;
using OpenPmsDentalTests;
using UnitTestsCore;

namespace BPROCTests {
	[TestClass]
	public class PrivateFieldsDbTests {
		private const BindingFlags FLAGS=BindingFlags.Instance|BindingFlags.Static|BindingFlags.NonPublic|BindingFlags.Public;
		private const string DOB="3/17/1984";
		private const string DOB_MASKED="x/xx/xxxx";
		private const string SSN="000451234";
		private const string SSN_MASKED="xxx-xx-1234";
		private Patient _patient=null!;
		private TestUser? _testUser;
		private bool _isDobMasked;
		private bool _isSsnMasked;

		[TestInitialize]
		public void TestInitialize() {
			ProcDb.Begin();
			_isDobMasked=PrefC.GetBool(PrefName.PatientDOBMasked);
			_isSsnMasked=PrefC.GetBool(PrefName.PatientSSNMasked);
			SetPrefs(false,false);
			Patient patient=PatientT.CreatePatient(lName:"Sample",fName:"Jane"+Guid.NewGuid().ToString("N").Substring(0,6),birthDate:new DateTime(1984,3,17));
			Patient patientOld=patient.Copy();
			patient.SSN=SSN;
			patient.City="Oldtown";
			Patients.Update(patient,patientOld);
			_patient=Patients.GetPat(patient.PatNum);
		}

		[TestCleanup]
		public void TestCleanup() {
			_testUser?.Dispose();
			if(ProcDb.SkipReason==null) {
				SetPrefs(_isDobMasked,_isSsnMasked);
			}
		}

		private static void SetPrefs(bool isDobMasked,bool isSsnMasked) {
			Prefs.UpdateBool(PrefName.PatientDOBMasked,isDobMasked);
			Prefs.UpdateBool(PrefName.PatientSSNMasked,isSsnMasked);
			Prefs.RefreshCache();
		}

		///<summary>A user who may do all these windows need, but see neither value.</summary>
		private void SignInWithoutTheRights(params EnumPermType[] arrayPermTypes) {
			_testUser=new TestUser(arrayPermTypes.Concat(new[] { EnumPermType.ReferralAdd,EnumPermType.ReferralEdit,EnumPermType.PatientEdit,EnumPermType.SheetEdit,EnumPermType.Reports }).ToArray());
		}

		private PatientFieldShown Birthdate(PatientImports.FieldViewPlace fieldViewPlace=PatientImports.FieldViewPlace.AppointmentEdit) {
			return PatientFieldShown.Birthdate(_patient.PatNum,_patient.Birthdate,fieldViewPlace);
		}

		private PatientFieldShown Ssn(PatientImports.FieldViewPlace fieldViewPlace=PatientImports.FieldViewPlace.ReferralEdit) {
			return PatientFieldShown.Ssn(_patient.PatNum,_patient.SSN,fieldViewPlace);
		}

		private List<string> GetViewLines() {
			return DataCore.GetTable("SELECT LogText FROM securitylog WHERE PatNum="+POut.Long(_patient.PatNum)+" AND PermType IN("+(int)EnumPermType.PatientDOBView+","+(int)EnumPermType.PatientSSNView
				+") ORDER BY SecurityLogNum").Rows.Cast<System.Data.DataRow>().Select(x => x[0].ToString()!).ToList();
		}

		#region The rule
		[TestMethod]
		public void WithoutTheRight_BothAreMasked_AndThereIsNoView() {
			SignInWithoutTheRights();
			foreach((PatientFieldShown patientFieldShown,string masked,string full) in new[] { (Birthdate(),DOB_MASKED,DOB),(Ssn(),SSN_MASKED,SSN) }) {
				Assert.AreEqual(masked,patientFieldShown.Text);
				Assert.AreEqual(full,patientFieldShown.TextFull);
				Assert.IsFalse(patientFieldShown.CanView);
				patientFieldShown.View();
				Assert.IsTrue(patientFieldShown.IsHidden);
			}
			Assert.AreEqual(0,GetViewLines().Count);
			Assert.AreEqual("",PatientFieldShown.Birthdate(_patient.PatNum,DateTime.MinValue,PatientImports.FieldViewPlace.AppointmentEdit).Text);
			Assert.IsFalse(PatientFieldShown.Ssn(_patient.PatNum,"",PatientImports.FieldViewPlace.ReferralEdit).IsHidden,"There is nothing to hide.");
		}

		[TestMethod]
		public void WithTheRight_ThePreferenceMasks_AndViewShowsAndWritesItsLine() {
			SignInWithoutTheRights(EnumPermType.PatientDOBView,EnumPermType.PatientSSNView);
			Assert.AreEqual(DOB,Birthdate().Text);
			Assert.AreEqual(SSN,Ssn().Text);
			SetPrefs(true,true);
			PatientFieldShown patientFieldShownDob=Birthdate();
			PatientFieldShown patientFieldShownSsn=Ssn();
			Assert.AreEqual(DOB_MASKED+" "+SSN_MASKED,patientFieldShownDob.Text+" "+patientFieldShownSsn.Text);
			patientFieldShownDob.View();
			patientFieldShownSsn.View();
			patientFieldShownSsn.View();//in sight already: no second line
			Assert.AreEqual(DOB+" "+SSN,patientFieldShownDob.Text+" "+patientFieldShownSsn.Text);
			List<string> listLines=GetViewLines();
			Assert.AreEqual(2,listLines.Count,string.Join("|",listLines));
			StringAssert.Contains(listLines[0],"Edit Appointment");
			StringAssert.Contains(listLines[1],"Edit Referral");
			Assert.IsFalse(listLines.Any(x => x.Contains(SSN) || x.Contains(DOB)));
		}

		///<summary>Each place has its own words in the Audit Trail.</summary>
		[TestMethod]
		public void EveryPlace_HasItsWords() {
			SignInWithoutTheRights(EnumPermType.PatientDOBView);
			SetPrefs(true,false);
			foreach(PatientImports.FieldViewPlace fieldViewPlace in Enum.GetValues(typeof(PatientImports.FieldViewPlace))) {
				Birthdate(fieldViewPlace).View();
			}
			Assert.AreEqual(Enum.GetValues(typeof(PatientImports.FieldViewPlace)).Length,GetViewLines().Distinct().Count());
		}
		#endregion The rule

		#region Grids and boxes
		private static GridOD MakeGrid(params PatientFieldShown[] arrayPatientFieldShowns) {
			GridOD gridOD=new GridOD { Width=400,Height=200 };
			gridOD.BeginUpdate();
			arrayPatientFieldShowns.ToList().ForEach(x => gridOD.Columns.Add(new GridColumn("Value",120)));
			GridRow gridRow=new GridRow();
			arrayPatientFieldShowns.ToList().ForEach(x => gridRow.Cells.Add(new GridCellPatientField(x)));
			gridOD.ListGridRows.Add(gridRow);
			gridOD.EndUpdate();
			return gridOD;
		}

		private static string GetTexts(GridOD gridOD) {
			return string.Join(" ",gridOD.ListGridRows[0].Cells.Select(x => x.Text));
		}

		[TestMethod]
		public void AGrid_IsMaskedOnTheScreen_AndWholeOnPaperAndInFiles() {
			SignInWithoutTheRights();
			WindowRig.Run(() => {
				using GridOD gridOD=MakeGrid(Birthdate(),Ssn());
				Assert.AreEqual(DOB_MASKED+" "+SSN_MASKED,GetTexts(gridOD));
				Assert.AreEqual(DOB+" "+SSN,string.Join(" ",gridOD.ListGridRows[0].Cells.Select(x => x.TextFull)),"What Export writes.");
				string printed="";
				Assert.AreEqual(7,PatientFieldView.PrintPage(gridOD,() => {
					printed=GetTexts(gridOD);
					return 7;
				}));
				Assert.AreEqual(DOB+" "+SSN,printed);
				Assert.AreEqual(DOB_MASKED+" "+SSN_MASKED,GetTexts(gridOD));
				Assert.ThrowsExactly<InvalidOperationException>(() => PatientFieldView.PrintPage(gridOD,() => throw new InvalidOperationException()));
				Assert.AreEqual(DOB_MASKED+" "+SSN_MASKED,GetTexts(gridOD),"Masked again also when the printer fails.");
			});
		}

		[TestMethod]
		public void AGrid_ViewShowsThatValueOnly_InEachCellThatHasIt() {
			SignInWithoutTheRights(EnumPermType.PatientDOBView,EnumPermType.PatientSSNView);
			SetPrefs(true,true);
			WindowRig.Run(() => {
				PatientFieldShown patientFieldShown=Birthdate();
				using GridOD gridOD=MakeGrid(patientFieldShown,Ssn(),patientFieldShown);
				PatientFieldView.View(gridOD,0,patientFieldShown);
				Assert.AreEqual(DOB+" "+SSN_MASKED+" "+DOB,GetTexts(gridOD));
			});
			Assert.AreEqual(1,GetViewLines().Count);
		}

		[TestMethod]
		public void ABox_IsReadOnlyWhileMasked_AndHasViewOnlyWithTheRight() {
			SignInWithoutTheRights(EnumPermType.PatientDOBView);
			SetPrefs(true,true);
			WindowRig.Run(() => {
				using TextBox textBox=new TextBox { Width=113 };
				PatientFieldBox patientFieldBox=new PatientFieldBox(textBox);
				patientFieldBox.Set(Birthdate());
				Assert.IsTrue(patientFieldBox.IsHidden && textBox.ReadOnly && patientFieldBox.Button!=null);
				Assert.AreEqual(DOB_MASKED,textBox.Text);
				patientFieldBox.View();
				Assert.IsFalse(patientFieldBox.IsHidden || textBox.ReadOnly || patientFieldBox.Button!=null);
				Assert.AreEqual(DOB,textBox.Text);
				patientFieldBox.Set(Ssn());//without the right to the number
				Assert.IsTrue(patientFieldBox.IsHidden && textBox.ReadOnly && patientFieldBox.Button==null);
				patientFieldBox.Set(null);
				Assert.AreEqual("",textBox.Text);
				Assert.IsFalse(textBox.ReadOnly);
			});
		}
		#endregion Grids and boxes

		#region Opened masked, saved without a change
		[TestMethod]
		public void EditScreening_SavedWithAMask_KeepsTheBirthDate() {
			SignInWithoutTheRights();
			ScreenGroup screenGroup=new ScreenGroup { Description="Sample school",SGDate=DateTime.Today,ProvName="",County="",GradeSchool="" };
			ScreenGroups.Insert(screenGroup);
			OpenPmsDentalBusiness.Screen screen=new OpenPmsDentalBusiness.Screen { ScreenGroupNum=screenGroup.ScreenGroupNum,ScreenGroupOrder=1,Birthdate=_patient.Birthdate,Comments="" };
			Screens.Insert(screen);
			WindowRig.Run(() => {
				using FormScreenEdit formScreenEdit=new FormScreenEdit { ScreenGroupCur=screenGroup,ScreenCur=Screens.GetScreensForGroup(screenGroup.ScreenGroupNum)[0].Copy(),
					ScreenPatCur=new ScreenPat { PatNum=_patient.PatNum } };
				Assert.AreNotEqual(IntPtr.Zero,formScreenEdit.Handle);
				WindowRig.Call(formScreenEdit,"FormScreenEdit_Load");
				Assert.AreEqual(DOB_MASKED,WindowRig.Get<TextBoxBase>(formScreenEdit,"textBirthdate").Text);
				System.ComponentModel.CancelEventArgs cancelEventArgs=new System.ComponentModel.CancelEventArgs();
				WindowRig.CallWith(formScreenEdit,"textBirthdate_Validating",cancelEventArgs);
				Assert.IsFalse(cancelEventArgs.Cancel);
				WindowRig.Call(formScreenEdit,"butSave_Click");
				Assert.AreEqual(DialogResult.OK,formScreenEdit.DialogResult);
			});
			OpenPmsDentalBusiness.Screen screenSaved=Screens.GetScreensForGroup(screenGroup.ScreenGroupNum).Single();
			Assert.AreEqual(_patient.Birthdate,screenSaved.Birthdate);
			Assert.AreEqual(Patients.DateToAge(_patient.Birthdate),screenSaved.Age,"The age is still made from the date.");
		}

		///<summary>The OpenPMS API can leave the birth date out: the box has the mask, not nothing, so that no other date is typed in its place, and Save changes nothing of it.</summary>
		[TestMethod]
		public void EditScreening_WithoutTheBirthDate_ShowsAMask() {
			SignInWithoutTheRights();
			ScreenGroup screenGroup=new ScreenGroup { Description="Sample school 2",SGDate=DateTime.Today,ProvName="",County="",GradeSchool="" };
			ScreenGroups.Insert(screenGroup);
			OpenPmsDentalBusiness.Screen screen=new OpenPmsDentalBusiness.Screen { ScreenGroupNum=screenGroup.ScreenGroupNum,ScreenGroupOrder=1,Comments="" };
			typeof(TableBase).GetMethod("SetColumnsNotKnown",FLAGS)!.Invoke(screen,new object[] { new[] { nameof(screen.Birthdate) } });
			WindowRig.Run(() => {
				using FormScreenEdit formScreenEdit=new FormScreenEdit { ScreenGroupCur=screenGroup,ScreenCur=screen,ScreenPatCur=new ScreenPat { PatNum=_patient.PatNum } };
				Assert.AreNotEqual(IntPtr.Zero,formScreenEdit.Handle);
				WindowRig.Call(formScreenEdit,"FormScreenEdit_Load");
				TextBoxBase textBirthdate=WindowRig.Get<TextBoxBase>(formScreenEdit,"textBirthdate");
				Assert.AreEqual(Patients.GetBirthdateMask(),textBirthdate.Text);
				Assert.IsTrue(textBirthdate.ReadOnly);
			});
		}

		///<summary>The window reads its box back into the patient it was given.</summary>
		[TestMethod]
		public void Infobutton_WithAMask_KeepsThePatientsBirthDate() {
			SignInWithoutTheRights();
			Patient patient=_patient.Copy();
			WindowRig.Run(() => {
				using FormInfobutton formInfobutton=new FormInfobutton { PatientCur=patient };
				Assert.AreNotEqual(IntPtr.Zero,formInfobutton.Handle);
				WindowRig.Call(formInfobutton,"FormInfobutton_Load");
				Assert.AreEqual(DOB_MASKED,WindowRig.Get<TextBoxBase>(formInfobutton,"textPatBirth").Text);
				typeof(FormInfobutton).GetMethod("IsValidHL7DataSet",FLAGS)!.Invoke(formInfobutton,null);
			},form => {//Would you like to continue anyways?
				System.Windows.Forms.Button button=form.Controls.OfType<System.Windows.Forms.Button>().Single(x => x.Text=="&No");
				form.BeginInvoke(new Action(() => button.PerformClick()));
				return true;
			});
			Assert.AreEqual(_patient.Birthdate,patient.Birthdate);
		}

		///<summary>The form was filled with the masks and came back with them; the city is new.</summary>
		[TestMethod]
		public void ImportForm_WithMasks_KeepsBoth_AndShowsNeither() {
			SignInWithoutTheRights();
			ImportCity(patientFieldsOnForm:("xx/xx/xxxx",SSN_MASKED),(form,grid) => {
				GridRow gridRowDob=grid.ListGridRows.Single(x => x.Cells[0].Text=="Birthdate");
				GridRow gridRowSsn=grid.ListGridRows.Single(x => x.Cells[0].Text=="SSN");
				Assert.AreEqual(DOB_MASKED+" "+DOB_MASKED,gridRowDob.Cells[1].Text+" "+gridRowDob.Cells[3].Text);
				Assert.AreEqual(SSN_MASKED+" "+SSN_MASKED,gridRowSsn.Cells[1].Text+" "+gridRowSsn.Cells[3].Text);
				string log=(string)typeof(FormSheetImport).GetMethod("SecurityLogHelper",FLAGS)!.Invoke(form,null)!;
				Assert.IsFalse(log.Contains("Birthdate") || log.Contains("SSN"),"Nothing of them changes: "+log);
			});
			Patient patient=Patients.GetPat(_patient.PatNum);
			Assert.AreEqual("Newtown",patient.City);
			Assert.AreEqual(_patient.Birthdate,patient.Birthdate);
			Assert.AreEqual(SSN,patient.SSN);
		}

		///<summary>Ticked rows of a masked value write the patient's own, never the mask.</summary>
		[TestMethod]
		public void ImportForm_AMaskedRowTicked_WritesThePatientsOwn() {
			SignInWithoutTheRights();
			ImportCity(patientFieldsOnForm:("xx/xx/xxxx",SSN_MASKED),(form,grid) => {
				foreach(string fieldName in new[] { "Birthdate","SSN" }) {
					WindowRig.CallWith(form,"gridMain_CellClick",new ODGridClickEventArgs(4,grid.ListGridRows.ToList().FindIndex(x => x.Cells[0].Text==fieldName),MouseButtons.Left));
				}
				Assert.AreEqual("X",grid.ListGridRows.Single(x => x.Cells[0].Text=="Birthdate").Cells[4].Text);
			});
			Patient patient=Patients.GetPat(_patient.PatNum);
			Assert.AreEqual(_patient.Birthdate,patient.Birthdate);
			Assert.AreEqual(SSN,patient.SSN);
		}

		///<summary>What the patient wrote is the patient's answer: shown, and imported. The value it replaces is masked.</summary>
		[TestMethod]
		public void ImportForm_WhatThePatientWrote_IsShownAndImported() {
			SignInWithoutTheRights();
			ImportCity(patientFieldsOnForm:("3/18/1984","000-45-9876"),(form,grid) => {
				GridRow gridRow=grid.ListGridRows.Single(x => x.Cells[0].Text=="Birthdate");
				Assert.AreEqual(DOB_MASKED+" 3/18/1984 X",gridRow.Cells[1].Text+" "+gridRow.Cells[3].Text+" "+gridRow.Cells[4].Text);
				StringAssert.Contains((string)typeof(FormSheetImport).GetMethod("SecurityLogHelper",FLAGS)!.Invoke(form,null)!,"Birthdate changed from '"+DOB+"' to '3/18/1984'","Stored whole.");
			});
			Patient patient=Patients.GetPat(_patient.PatNum);
			Assert.AreEqual(new DateTime(1984,3,18),patient.Birthdate);
			Assert.AreEqual("000459876",patient.SSN);
		}

		private void ImportCity((string dob,string ssn) patientFieldsOnForm,Action<FormSheetImport,GridOD> action) {
			EFormField Field(string dbLink,string value) =>
				new EFormField { FieldType=EnumEFormFieldType.TextField,DbLink=dbLink,ValueString=value,ValueLabel="" };
			EForm eForm=new EForm { PatNum=_patient.PatNum,Description="Synthetic",DateTimeShown=DateTime.Now,ListEFormFields=new List<EFormField> {
				Field("Birthdate",patientFieldsOnForm.dob),Field("SSN",patientFieldsOnForm.ssn),Field("City","Newtown") } };
			WindowRig.Run(() => {
				using FormSheetImport formSheetImport=new FormSheetImport { EFormCur=eForm };
				Assert.AreNotEqual(IntPtr.Zero,formSheetImport.Handle);
				WindowRig.Call(formSheetImport,"FormSheetImport_Load");
				action(formSheetImport,WindowRig.Get<GridOD>(formSheetImport,"gridMain"));
				WindowRig.Call(formSheetImport,"butImport_Click");
			});
		}

		///<summary>A new referral made from the patient copies the number itself, however it is shown; saving the referral again leaves it.</summary>
		[TestMethod]
		[Timeout(180000)]
		public void EditReferral_CopiesTheNumberItself_AndKeepsItWhenSavedAgain() {
			SignInWithoutTheRights();
			SaveReferral(new Referral { PatNum=_patient.PatNum },isNew:true);
			Referral referral=GetReferral();
			Assert.AreEqual(SSN,referral.SSN);
			SaveReferral(referral,isNew:false);
			Assert.AreEqual(SSN,GetReferral().SSN);
			Assert.AreEqual("noted",GetReferral().Note);
		}

		private Referral GetReferral() {
			Cache.Refresh(InvalidType.Referral);
			return Referrals.GetFirstOrDefault(x => x.PatNum==_patient.PatNum);
		}

		private static void SaveReferral(Referral referral,bool isNew) {
			WindowRig.Run(() => {
				FrmReferralEdit frmReferralEdit=new FrmReferralEdit(referral) { IsNew=isNew };
				frmReferralEdit.Show();
				((Form)typeof(FrmODBase).GetField("_formFrame",FLAGS)!.GetValue(frmReferralEdit)!).Location=new System.Drawing.Point(-10000,-10000);
				System.Windows.Forms.Application.DoEvents();
				object Get(string name) => typeof(FrmReferralEdit).GetField(name,FLAGS)!.GetValue(frmReferralEdit)!;
				object textSSN=Get("textSSN");
				Assert.AreEqual(SSN_MASKED,textSSN.GetType().GetProperty("Text")!.GetValue(textSSN));
				object textNotes=Get("textNotes");
				textNotes.GetType().GetProperty("Text")!.SetValue(textNotes,"noted");
				typeof(FrmReferralEdit).GetMethod("butSave_Click",FLAGS)!.Invoke(frmReferralEdit,new object?[] { null,EventArgs.Empty });
				System.Windows.Forms.Application.DoEvents();
			});
		}
		#endregion Opened masked, saved without a change

		#region Texts
		[TestMethod]
		public void TheTitleBar_HasNoBirthDate_WithoutTheRight() {
			long showIDinTitleBar=PrefC.GetLong(PrefName.ShowIDinTitleBar);
			Prefs.UpdateLong(PrefName.ShowIDinTitleBar,3);
			Prefs.RefreshCache();
			try {
				SignInWithoutTheRights();
				Assert.IsFalse(PatientL.GetMainTitle(_patient,0).Contains(DOB));
				Assert.IsFalse(PatientL.GetMainTitleSamePat().Contains(DOB));
				_testUser!.Grant(EnumPermType.PatientDOBView);
				StringAssert.Contains(PatientL.GetMainTitle(_patient,0)," - "+DOB);
				StringAssert.Contains(PatientL.GetMainTitleSamePat()," - "+DOB);
			}
			finally {
				PatientL.GetMainTitle(null,0);
				Prefs.UpdateLong(PrefName.ShowIDinTitleBar,showIDinTitleBar);
				Prefs.RefreshCache();
			}
		}

		[TestMethod]
		public void TheMessageOfASharedAddress_NamesThePatient_WithoutTheBirthDate() {
			SignInWithoutTheRights();
			string message=PatientEmailRule.GetMessage("Sample","Jane",_patient.Birthdate);
			StringAssert.Contains(message,"Sample, Jane");
			Assert.IsFalse(message.Contains(DOB) || message.Contains("born"),message);
		}

		[TestMethod]
		public void WhatASynchOfACloneChanged_IsMasked() {
			SignInWithoutTheRights();
			PatientCloneDemographicChanges patientCloneDemographicChanges=new PatientCloneDemographicChanges { ListFieldsUpdated=new List<PatientCloneField> {
				new PatientCloneField("Birthdate","",DOB),new PatientCloneField("SSN","000459876",SSN),new PatientCloneField("City","Oldtown","Newtown") },ListFieldsCleared=new List<string>() };
			Assert.AreEqual("Birthdate changed from blank to "+DOB_MASKED+"\r\nSSN changed from xxx-xx-9876 to "+SSN_MASKED+"\r\nCity changed from Oldtown to Newtown\r\n",
				typeof(Patients).GetMethod("GetDemographicChangesText",FLAGS)!.Invoke(null,new object[] { patientCloneDemographicChanges }));
		}

		///<summary>A dashboard is a screen; a letter is paper.</summary>
		[TestMethod]
		public void ADashboardIsMasked_ALetterIsNot() {
			SignInWithoutTheRights();
			string Fill(SheetTypeEnum sheetType) {
				Sheet sheet=new Sheet { SheetType=sheetType,PatNum=_patient.PatNum,DateTimeSheet=DateTime.Now,Description="Synthetic",Parameters=new List<SheetParameter> {
					new SheetParameter(true,"PatNum") { ParamValue=_patient.PatNum } },
					SheetFields=new List<SheetField> { new SheetField { SheetFieldNum=1,FieldType=SheetFieldType.StaticText,FieldName="",FieldValue="[Birthdate] [SSN]" } } };
				SheetFiller.FillFields(sheet);
				return sheet.SheetFields[0].FieldValue;
			}
			string letter=Fill(SheetTypeEnum.PatientLetter);
			StringAssert.Contains(letter,DOB);
			Assert.IsFalse(letter.Contains("x"),letter);
			Assert.AreEqual(DOB_MASKED+" "+SSN_MASKED,Fill(SheetTypeEnum.PatientDashboardWidget));
		}
		#endregion Texts

		#region The payer's messages (ERA)
		///<summary>With the qualifier 34 the identification is a Social Security number: masked for everybody, also with the right, as the message may have no patient whose Audit Trail could take the look.</summary>
		[TestMethod]
		public void AnEra_MasksASocialSecurityNumber_OnTheScreenOnly() {
			SignInWithoutTheRights(EnumPermType.PatientDOBView,EnumPermType.PatientSSNView);
			Hx835_Name Name(string qualifier,string id) => new Hx835_Name { Fname="JANE",Mname="",Lname="SAMPLE",Suffix="",SubscriberIdTypeDesc=qualifier,SubscriberId=id };
			Hx835_Name nameSsn=Name("34",SSN);
			Assert.AreEqual("JANE SAMPLE - 34: "+SSN_MASKED,nameSsn.GetShown());
			Assert.AreEqual("JANE SAMPLE - 34: "+SSN,nameSsn.ToString(),"Paper, and what is stored.");
			Assert.AreEqual("JANE SAMPLE - 34: "+SSN_MASKED,Hx835_Name.GetTextShown(nameSsn.ToString()),"A stored one.");
			Assert.AreEqual("34: "+SSN_MASKED,Hx835_Name.GetTextShown("34: "+SSN),"Without a name.");
			Assert.AreEqual("(12)",Hx835_Name.GetTextShown("(12)"));
			Assert.AreEqual("",Hx835_Name.GetTextShown(null!));
			Assert.AreEqual("JANE SAMPLE - MI: "+SSN,Name("MI",SSN).GetShown(),"A member number is none.");
			Assert.AreEqual("JANE SAMPLE",Name("34","").GetShown());
			Hx835_Claim hx835_Claim=new Hx835_Claim { PatientName=nameSsn,SubscriberName=nameSsn };
			Assert.AreEqual(SSN_MASKED,DisplayFields.EraClaimPaid.GetCellText(DisplayFields.EraClaimPaid.SubscriberId,hx835_Claim,""));
			Assert.AreEqual("JANE SAMPLE - 34: "+SSN_MASKED,DisplayFields.EraClaimPaid.GetCellText(DisplayFields.EraClaimPaid.Patient,hx835_Claim,""));
		}

		///<summary>The ERA windows show the person with GetShown; only paper, what is stored and the search for the patient read the name itself.</summary>
		[TestMethod]
		public void TheEraWindows_ShowThePersonMasked() {
			foreach((string file,int countPaper) in new[] { ("FormEtrans835ClaimEdit.cs",0),("FormEtrans835ProcEdit.cs",1),("FormEtrans835s.cs",0),("FormRpEraAutoProcessed.cs",0),("FormEtrans835Edit.cs",0) }) {
				string source=File.ReadAllText(TestDb.FindRepoFile(Path.Combine("OpenPmsDental","Forms",file)));
				Assert.AreEqual(countPaper,Regex.Matches(source,@"(?<!GetTextShown\(etrans835)\.(PatientName|SubscriberName)(\.ToString\(\)|;|\))").Count,file);
			}
		}
		///<summary>Synthetic, with the separators given. Without line breaks when wrap is false.</summary>
		private static string MakeX12(char element,char subelement,string segment) {
			string[] arraySegments=new[] {
				"ISA*00*          *00*          *ZZ*SENDER         *ZZ*RECEIVER       *261227*0930*^*00501*000000001*0*T*:",
				"GS*HC*SENDER*RECEIVER*20261227*0930*1*X*005010X224A2","ST*837*0001","NM1*85*1*SAMPLE*LEE****XX*1000000001","REF*SY*000459876","NM1*IL*1*SAMPLE*JANE****34*000451234",
				"DMG*D8*19840317*F","REF*0F*000451234","NM1*QC*1*SAMPLE*JANE****MI*W123456789","REF*G1*X***SY:000-45-9876","CAS*PR*34*120*1","CLM*000451234*120***11:B:1*Y","SE*10*0001","GE*1*1","IEA*1*000000001","" };
			return string.Join(segment,arraySegments).Replace('*',element).Replace(':',subelement);
		}

		[TestMethod]
		public void AnX12Message_IsMaskedWithAnySeparators() {
			foreach((char element,char subelement,string segment) in new[] { ('*',':',"~"),('*',':',"~\r\n"),('|','>',"'"),('\u001d','\u001f',"\u001c"),('*',':',"\n") }) {
				string text=MakeX12(element,subelement,segment);
				string expected=MakeX12(element,subelement,segment).Replace("000459876","xxxxx9876").Replace("000-45-9876","xxxxx9876").Replace("000451234","xxxxx1234");
				string shown=MessageTextShown.GetShown(text,isBirthdateHidden:false,isSsnHidden:true);
				Assert.AreEqual(expected,shown,"Only the numbers, also the member number and the claim's that are one; line breaks as they are.");
				Assert.AreEqual(text.Replace("19840317","xxxxxxxx"),MessageTextShown.GetShown(text,isBirthdateHidden:true,isSsnHidden:false));
				Assert.AreEqual(text,MessageTextShown.GetShown(text,isBirthdateHidden:false,isSsnHidden:false));
			}
			//Wrapped at 80 characters: shown in one line.
			string whole=MakeX12('*',':',"~");
			string wrapped=string.Join("\r\n",Enumerable.Range(0,(whole.Length+79)/80).Select(x => whole.Substring(x*80,Math.Min(80,whole.Length-x*80))));
			Assert.AreEqual(MessageTextShown.GetShown(whole,true,true),MessageTextShown.GetShown(wrapped,true,true));
			Assert.IsFalse(MessageTextShown.GetShown(wrapped,true,true).Contains("0004512"));
		}

		///<summary>A plain report stays readable: only what looks like a Social Security number or a birth date is masked.</summary>
		[TestMethod]
		public void AReportThatIsNoMessage_IsShown_WithWhatLooksPrivateMasked() {
			foreach((string text,string shown) in new[] {
				("CLAIM 123456789 REJECTED: JANE SAMPLE 000-45-1234 NOT ELIGIBLE 12/01/2026","CLAIM 123456789 REJECTED: JANE SAMPLE xxx-xx-1234 NOT ELIGIBLE 12/01/2026"),
				("SSN: 000451234","SSN: xxxxx1234"),
				("SSN000451234","SSNxxxxx1234"),
				("Social Security Number is 000 45 1234.\r\nTrace 000451234","Social Security Number is xxx xx 1234.\r\nTrace xxxxx1234"),
				("SUBSCRIBER ID NOT FOUND (000451234) CLAIM NO 987654321","SUBSCRIBER ID NOT FOUND (xxxxx1234) CLAIM NO 987654321"),
				("Member ID=000451234;SubscriberID:000459876","Member ID=xxxxx1234;SubscriberID:xxxxx9876"),
				("MEMBER ID INVALID FOR CLAIM 123456789","MEMBER ID INVALID FOR CLAIM 123456789"),
				("MEMBER ID W123456789 PHONE 555-555-0100, 1234567890","MEMBER ID W123456789 PHONE 555-555-0100, 1234567890"),
				("DOB 03/17/1984 SERVICE DATE 12/01/2026","DOB xx/xx/xxxx SERVICE DATE 12/01/2026"),
				("Date of birth: 3-17-84, seen 12-01-26","Date of birth: x-xx-xx, seen 12-01-26"),
				("BIRTH DATE 19840317 RECEIVED 20261201","BIRTH DATE xxxxxxxx RECEIVED 20261201"),
				("Patient birthdate Mar 17, 1984; PatientDOB=1984-03-17T00:00","Patient birthdate xxx xx, xxxx; PatientDOB=xxxx-xx-xxT00:00"),
				("BIRTH DATE MISSING. SERVICE DATE 12/01/2026","BIRTH DATE MISSING. SERVICE DATE 12/01/2026"),
				("CLAIM NO   SUBSCRIBER ID  BIRTHDATE   SERVICE\n---------  -------------  ----------  ----------\n123456789  000451234      03/17/1984  12/01/2026  INVALID GROUP\n",
					"CLAIM NO   SUBSCRIBER ID  BIRTHDATE   SERVICE\n---------  -------------  ----------  ----------\n123456789  xxxxx1234      xx/xx/xxxx  12/01/2026  INVALID GROUP\n") })
			{
				Assert.AreEqual(shown,MessageTextShown.GetShown(text,isBirthdateHidden:true,isSsnHidden:true));
				Assert.AreEqual(text,MessageTextShown.GetShown(text,isBirthdateHidden:false,isSsnHidden:false));
				Assert.AreEqual(text.Length,MessageTextShown.GetShown(text,isBirthdateHidden:true,isSsnHidden:false).Length);
			}
			Assert.AreEqual("",MessageTextShown.GetShown("",true,true));
			Assert.AreEqual("",MessageTextShown.GetShown(null,true,true));
		}

		///<summary>An X12 message that was cut off or has lost its beginning is no whole message: it is shown too, and its qualifiers still say what to mask.</summary>
		[TestMethod]
		public void AnX12MessageThatIsNotWhole_IsShownMasked() {
			string whole=MakeX12('*',':',"~");
			foreach(string text in new[] { whole.Substring(0,whole.IndexOf("CLM*",StringComparison.Ordinal)),whole.Substring(whole.IndexOf("ST*",StringComparison.Ordinal)),whole.Replace("IEA*","XXX*") }) {
				string shown=MessageTextShown.GetShown(text,isBirthdateHidden:true,isSsnHidden:true);
				Assert.IsFalse(Regex.IsMatch(shown,"0004512|0004598|000-45|19840317"),shown);
				Assert.AreEqual(text.Length,shown.Length);
				StringAssert.Contains(shown,"NM1*QC*1*SAMPLE*JANE****MI*W123456789");
			}
		}

		///<summary>The claim's patient and subscriber are known: their own values are masked wherever they stand, also in a CDAnet message, whose fields have no separators.</summary>
		[TestMethod]
		public void ThePatientsOwnValues_AreMaskedWhereverTheyStand() {
			SignInWithoutTheRights();
			Patient patientSubscriber=PatientT.CreatePatient(lName:"Sample",fName:"Lee",birthDate:new DateTime(1950,11,2));
			Patient patientOld=patientSubscriber.Copy();
			patientSubscriber.SSN="000459876";
			Patients.Update(patientSubscriber,patientOld);
			InsSub insSub=new InsSub { Subscriber=patientSubscriber.PatNum,SubscriberID="W1",PlanNum=0,BenefitNotes="",SubscNote="" };
			InsSubs.Insert(insSub);
			Claim claim=new Claim { PatNum=_patient.PatNum,InsSubNum=insSub.InsSubNum,ClaimStatus="S",ClaimType="P",DateService=new DateTime(2026,12,1) };
			Claims.Insert(claim);
			string text="REJECTED 000451234/000-45-9876 JANE 3/17/1984, LEE 19501102, SEEN 12/1/2026\r\nABC0000004512341984031700012\r\nCLAIM 123456789";
			Assert.AreEqual("REJECTED xxxxx1234/xxx-xx-9876 JANE x/xx/xxxx, LEE xxxxxxxx, SEEN 12/1/2026\r\nABC000xxxxx1234xxxxxxxx00012\r\nCLAIM 123456789",
				MessageTextShown.GetShown(text,new Etrans { ClaimNum=claim.ClaimNum }));
			Assert.AreEqual(text.Replace("000-45-","xxx-xx-"),MessageTextShown.GetShown(text),"Nobody known: only what is written as a Social Security number.");
			_testUser!.Grant(EnumPermType.PatientDOBView);
			_testUser.Grant(EnumPermType.PatientSSNView);
			Assert.AreEqual(text,MessageTextShown.GetShown(text,new Etrans { ClaimNum=claim.ClaimNum }));
		}

		///<summary>An acknowledgment, a claim status response or a report names nobody: the persons are those of the claims that it answers. So with a claim's transaction whose message or answer is of a whole batch.</summary>
		[TestMethod]
		public void AnAnswerToABatch_IsMaskedByThePersonsOfItsClaims() {
			SignInWithoutTheRights();
			Patient patientOther=PatientT.CreatePatient(lName:"Sample",fName:"Lee",birthDate:new DateTime(1950,11,2));
			Patient patientOld=patientOther.Copy();
			patientOther.SSN="000459876";
			Patients.Update(patientOther,patientOld);
			InsSub insSub=new InsSub { Subscriber=_patient.PatNum,SubscriberID="W1",PlanNum=0,BenefitNotes="",SubscNote="" };
			InsSubs.Insert(insSub);
			Claim claim=new Claim { PatNum=patientOther.PatNum,InsSubNum2=insSub.InsSubNum,ClaimStatus="S",ClaimType="S",DateService=new DateTime(2026,12,1) };
			Claims.Insert(claim);
			string text="IK4 000451234, 000459876, 3/17/1984, 19501102, 123456789";
			string shown="IK4 xxxxx1234, xxxxx9876, x/xx/xxxx, xxxxxxxx, 123456789";
			EtransMessageText etransMessageText=new EtransMessageText { MessageText=text };
			EtransMessageTexts.Insert(etransMessageText);
			Etrans etransAck=new Etrans { Etype=EtransType.Acknowledge_999,EtransMessageTextNum=etransMessageText.EtransMessageTextNum,DateTimeTrans=DateTime.Now,Note="",AckCode="" };
			Etranss.Insert(etransAck);
			//A transaction without a message or an answer has 0 for it: that is no batch, else every person of the table would count.
			Etranss.Insert(new Etrans { Etype=EtransType.ClaimSent,ClaimNum=claim.ClaimNum,PatNum=patientOther.PatNum,DateTimeTrans=DateTime.Now,Note="",AckCode="" });
			Assert.AreEqual(0,Etranss.GetPersons(new Etrans()).Count);
			Etrans etransAlone=new Etrans { Etype=EtransType.ClaimSent,PatNum=_patient.PatNum,DateTimeTrans=DateTime.Now,Note="",AckCode="" };
			Etranss.Insert(etransAlone);
			CollectionAssert.AreEqual(new[] { _patient.PatNum },Etranss.GetPersons(etransAlone).Select(x => x.PatNum).ToArray());
			Assert.AreEqual(text,MessageTextShown.GetShown(text,etransAck),"It answers nothing that is known.");
			Etrans etransClaim=new Etrans { Etype=EtransType.ClaimSent,ClaimNum=claim.ClaimNum,PatNum=patientOther.PatNum,AckEtransNum=etransAck.EtransNum,DateTimeTrans=DateTime.Now,Note="",AckCode="" };
			Etranss.Insert(etransClaim);
			Etrans etransSameBatch=new Etrans { Etype=EtransType.ClaimSent,AckEtransNum=etransAck.EtransNum,DateTimeTrans=DateTime.Now,Note="",AckCode="" };
			Etranss.Insert(etransSameBatch);
			CollectionAssert.AreEquivalent(new[] { _patient.PatNum,patientOther.PatNum },Etranss.GetPersons(etransAck).Select(x => x.PatNum).ToArray());
			Assert.AreEqual(shown,MessageTextShown.GetShown(text,etransAck));
			Assert.AreEqual(shown,MessageTextShown.GetShown(text,etransSameBatch));
			Etrans etransSameMessage=new Etrans { EtransMessageTextNum=etransMessageText.EtransMessageTextNum };
			etransClaim.EtransMessageTextNum=etransMessageText.EtransMessageTextNum;
			Etranss.Update(etransClaim);
			Assert.AreEqual(shown,MessageTextShown.GetShown(text,etransSameMessage),"One 837 holds all claims of its batch.");
		}

		///<summary>Raw Message of an ERA: the patients and the subscribers of the claims that its payments were matched with, those of another payment of the same message too. One taken off its claim names nobody.</summary>
		[TestMethod]
		public void AnEra_IsMaskedByThePersonsOfItsMatchedClaims() {
			SignInWithoutTheRights();
			Patient patientOther=PatientT.CreatePatient(lName:"Sample",fName:"Lee",birthDate:new DateTime(1950,11,2));
			InsSub insSub=new InsSub { Subscriber=_patient.PatNum,SubscriberID="W1",PlanNum=0,BenefitNotes="",SubscNote="" };
			InsSubs.Insert(insSub);
			Claim claim=new Claim { PatNum=patientOther.PatNum,InsSubNum=insSub.InsSubNum,ClaimStatus="S",ClaimType="P",DateService=new DateTime(2026,12,1) };
			Claims.Insert(claim);
			string text="ISA*SYNTHETIC~NM1*QC*1*SAMPLE*JANE****MI*000451234~DTM*232*19840317~DTM*233*20261201~NM1*QC*1*SAMPLE*LEE****MI*W19501102~";
			EtransMessageText etransMessageText=new EtransMessageText { MessageText=text };
			EtransMessageTexts.Insert(etransMessageText);
			Etrans[] arrayEtranss=Enumerable.Range(0,2).Select(x => new Etrans { Etype=EtransType.ERA_835,EtransMessageTextNum=etransMessageText.EtransMessageTextNum,DateTimeTrans=DateTime.Now,Note="",AckCode="" }).ToArray();
			foreach(Etrans etrans in arrayEtranss) {
				Etranss.Insert(etrans);
			}
			Etrans835Attaches.Insert(new Etrans835Attach { EtransNum=arrayEtranss[0].EtransNum,ClaimNum=0,ClpSegmentIndex=3,DateTimeEntry=DateTime.Now });
			Assert.AreEqual(0,Etranss.GetPersons(arrayEtranss[0]).Count);
			Etrans835Attaches.Insert(new Etrans835Attach { EtransNum=arrayEtranss[1].EtransNum,ClaimNum=claim.ClaimNum,ClpSegmentIndex=9,DateTimeEntry=DateTime.Now });
			foreach(Etrans etrans in arrayEtranss) {
				CollectionAssert.AreEquivalent(new[] { _patient.PatNum,patientOther.PatNum },Etranss.GetPersons(etrans).Select(x => x.PatNum).ToArray());
				string shown=MessageTextShown.GetShown(text,etrans);
				Assert.IsFalse(shown.Contains("000451234") || shown.Contains("19840317"),shown);
				StringAssert.Contains(shown,"20261201");
			}
		}

		///<summary>Masked away from the window's thread and once, however often it is opened; at once for a user with both rights.</summary>
		[TestMethod]
		public void AMessage_IsMaskedOnce_AwayFromTheWindow() {
			OpenPmsDental.MessageShown messageShownWhole=new OpenPmsDental.MessageShown("SSN "+SSN,null);
			Assert.IsTrue(messageShownWhole.GetAsync().IsCompleted);
			Assert.AreEqual("SSN "+SSN,messageShownWhole.GetAsync().Result);
			SignInWithoutTheRights();
			OpenPmsDental.MessageShown messageShown=new OpenPmsDental.MessageShown("SSN "+SSN+" 3/17/1984",new Etrans { PatNum=_patient.PatNum });
			System.Threading.Tasks.Task<string> task=messageShown.GetAsync();
			Assert.AreSame(task,messageShown.GetAsync());
			Assert.IsTrue(task.Wait(30000));
			Assert.AreEqual("SSN xxxxx1234 x/xx/xxxx",task.Result);
		}

		///<summary>READS-RD6: a text through the OpenPMS API is shown as it came, at once, without the sign-in for the clearinghouse; the windows say so themselves.</summary>
		[TestMethod]
		public void AMessageOfTheApi_IsShownAsItCame() {
			SignInWithoutTheRights();
			const string TEXT="REF*SY*xxxxx1234~DTP*472*D8*20261103~SVC 000-45-1234";
			foreach(bool isPage in new[] { false,true }) {
				System.Threading.Tasks.Task<string> task=new OpenPmsDental.MessageShown(TEXT,new Etrans { PatNum=_patient.PatNum },isPage,isAsItCame:true).GetAsync();
				Assert.IsTrue(task.IsCompleted);
				Assert.AreEqual(TEXT,task.Result);
			}
			foreach((string file,int count) in new[] { ("FormEtrans835Edit.cs",1),("FormEtrans277Edit.cs",1),("FormEtrans270Edit.cs",3),("FormEtransEdit.cs",2) }) {
				string source=File.ReadAllText(TestDb.FindRepoFile(Path.Combine("OpenPmsDental","Forms",file)));
				Assert.AreEqual(count,Regex.Matches(source,@"new MessageShown\(").Count,file);
				Assert.AreEqual(count,Regex.Matches(source,"isAsItCame:").Count,file);
			}
		}

		///<summary>PID-7 and PID-19, IN1-18 and IN1-49, and the guarantor's and next of kin's fields, with the separators that MSH names.</summary>
		[TestMethod]
		public void AnHl7Message_IsMaskedByItsFields() {
			string Fields(string id,params (int idx,string value)[] arrayFields) {
				string[] arrayValues=Enumerable.Repeat("",51).ToArray();
				arrayValues[0]=id;
				arrayFields.ToList().ForEach(x => arrayValues[x.idx]=x.value);
				return string.Join("|",arrayValues);
			}
			foreach((string lineBreak,char field,char component,char repetition) in new[] { ("\r",'|','^','~'),("\r\n",'|','^','~'),("\n",'#','@','!') }) {
				string Make(string ssn,string ssnDashes,string ssnInsured,string dob,string dobInsured) => (string.Join("\u0001",
					@"MSH|^~\&|LAB|SAMPLE|||20261201||ORU^R01|77|P|2.3",
					Fields("PID",(3,"77^^^A^MR~"+ssn+"^^^B^SS"),(5,"SAMPLE^JANE"),(7,dob),(13,"555-555-0100"),(19,ssnDashes)),
					Fields("IN1",(18,dobInsured),(36,ssnInsured),(49,ssnInsured)),
					Fields("GT1",(8,dobInsured),(12,ssnInsured)),
					"OBX|1|ST|A||19840317|123456789")).Replace('|',field).Replace('^',component).Replace('~',repetition).Replace("\u0001",lineBreak);
				string text=Make("000451234","000-45-1234","000459876","19840317","195011020000");
				Assert.AreEqual(Make("xxxxx1234","xxxxx1234","xxxxx9876","xxxxxxxx","xxxxxxxxxxxx"),MessageTextShown.GetShown(text,isBirthdateHidden:true,isSsnHidden:true));
				Assert.AreEqual(Make("000451234","000-45-1234","000459876","xxxxxxxx","xxxxxxxxxxxx"),MessageTextShown.GetShown(text,isBirthdateHidden:true,isSsnHidden:false));
				Assert.AreEqual(text,MessageTextShown.GetShown(text,isBirthdateHidden:false,isSsnHidden:false));
			}
		}

		///<summary>HL7 messages and MedLab's message files, in their windows.</summary>
		[TestMethod]
		public void AnHl7MessageInItsWindow_IsMasked() {
			SignInWithoutTheRights();
			string text="MSH|^~\\&|LAB\rPID|1||||SAMPLE^JANE||19840317||||||||||||"+SSN;
			string file=Path.Combine(Path.GetTempPath(),"OpenPms_"+Guid.NewGuid().ToString("N")+".hl7");
			File.WriteAllText(file,text);
			try {
				WindowRig.Run(() => {
					using FormHL7MsgEdit formHL7MsgEdit=new FormHL7MsgEdit { HL7MsgCur=new HL7Msg { MsgText=text,Note="" } };
					Assert.AreNotEqual(IntPtr.Zero,formHL7MsgEdit.Handle);
					WindowRig.Call(formHL7MsgEdit,"FormHL7DefSegmentEdit_Load");
					using FormMedLabHL7MsgText formMedLabHL7MsgText=new FormMedLabHL7MsgText { ListFileNamesDatesMod=new List<string[]> { new[] { file,"","" } } };
					Assert.AreNotEqual(IntPtr.Zero,formMedLabHL7MsgText.Handle);
					WindowRig.Call(formMedLabHL7MsgText,"FormMedLabHL7MsgText_Load");
					foreach(string shown in new[] { WindowRig.Get<TextBoxBase>(formHL7MsgEdit,"textMsgTxt").Text,WindowRig.Get<TextBoxBase>(formMedLabHL7MsgText,"textMain").Text }) {
						StringAssert.Contains(shown,"xxxxx1234");
						StringAssert.Contains(shown,"SAMPLE^JANE");
						Assert.IsFalse(shown.Contains(SSN) || shown.Contains("19840317"),shown);
					}
				});
			}
			finally {
				File.Delete(file);
			}
		}

		///<summary>The birth date that a laboratory's message names, in the windows that say whose lab it is.</summary>
		[TestMethod]
		public void TheBirthDateInALabsMessage_IsMaskedWithoutTheRight() {
			string pid="PID|1||||SAMPLE^JANE||19840317||||||||||||"+SSN;
			Assert.AreEqual("SAMPLE, JANE, 3/17/1984",MedLabPatientCheck.Read(pid).GetShown().Replace("03/","3/"));
			SignInWithoutTheRights();
			string dateMasked=Regex.Replace(new DateTime(1984,3,17).ToShortDateString(),"[0-9]","x");
			WindowRig.Run(() => {
				using FormMedLabEdit formMedLabEdit=new FormMedLabEdit { ListMedLabs=new List<MedLab> { new MedLab { OriginalPIDSegment=pid,SpecimenID="S",SpecimenIDFiller="S" } } };
				Assert.AreNotEqual(IntPtr.Zero,formMedLabEdit.Handle);
				WindowRig.Call(formMedLabEdit,"ShowMessagePatient");
				Assert.AreEqual("The laboratory's message is for SAMPLE, JANE, "+dateMasked+".",WindowRig.Get<Label>(formMedLabEdit,"labelMessagePatient").Text);
				using FormEhrLabOrderImport formEhrLabOrderImport=new FormEhrLabOrderImport { Hl7LabMessage="MSH|^~\\&|LAB\r\nPID|1||||SAMPLE^JANE||19840317|F||" };
				Assert.AreNotEqual(IntPtr.Zero,formEhrLabOrderImport.Handle);
				WindowRig.Call(formEhrLabOrderImport,"FillPatientInfo");
				Assert.AreEqual("xxxxxxxx",WindowRig.Get<Control>(formEhrLabOrderImport,"textBirthdate").Text);
			});
		}

		///<summary>Account at a collection agency: the raw message names the guarantor's and the patient's own values.</summary>
		[TestMethod]
		public void APlacementAtACollectionAgency_IsMaskedByItsFields() {
			string[] arrayNames=TsiMsgConstructor.GetPlacementFileHeader().Split('|');
			string[] arrayFields=arrayNames.Select(x => x.EndsWith("SSN") ? SSN : x.EndsWith("DOB") || x.EndsWith("BIRTH") ? "03171984" : x=="DATE OF DEBT" ? "12012026" : "A").ToArray();
			string text=string.Join("|",arrayFields);
			string expected=text.Replace(SSN,"xxxxx1234").Replace("03171984","xxxxxxxx");
			Assert.AreEqual(4,Regex.Matches(expected,"xxxxx1234|xxxxxxxx").Count);
			Assert.AreEqual(expected,MessageTextShown.GetPlacementShown(text,true,true));
			Assert.AreEqual(text,MessageTextShown.GetPlacementShown(text,false,false));
			string shifted=MessageTextShown.GetPlacementShown("A|"+text,true,true);
			Assert.IsFalse(shifted.Contains(SSN) || shifted.Contains("03171984"),"With a | in a name.");
			Assert.AreEqual("A|123456789|PF|12012026|10.00|0.00",MessageTextShown.GetPlacementShown("A|123456789|PF|12012026|10.00|0.00",true,true));
			StringAssert.Contains(File.ReadAllText(TestDb.FindRepoFile(Path.Combine("OpenPmsDental","Forms","FormTsiHistory.cs"))),"textRawMsg.Text=MessageTextShown.GetPlacementShown(_tsiTransLog.RawMsgText)");
		}

		///<summary>Send Claims' history: masked in the window, and the page it prints has the message itself.</summary>
		[TestMethod]
		public void AMessageInItsWindow_IsMasked_AndPrintedWhole() {
			SignInWithoutTheRights();
			string text=MakeX12('*',':',"~\r\n");
			WindowRig.Run(() => {
				EtransMessageText etransMessageText=new EtransMessageText { MessageText=text };
				EtransMessageTexts.Insert(etransMessageText);
				Etrans etrans=new Etrans { Etype=EtransType.ClaimSent,EtransMessageTextNum=etransMessageText.EtransMessageTextNum,DateTimeTrans=DateTime.Now,Note="",AckCode="" };
				using FormEtransEdit formEtransEdit=new FormEtransEdit { EtransCur=etrans };
				Assert.AreNotEqual(IntPtr.Zero,formEtransEdit.Handle);
				WindowRig.Call(formEtransEdit,"FormEtransEdit_Load");
				DateTime dateTimeEnd=DateTime.Now.AddSeconds(30);
				while(WindowRig.Get<RichTextBox>(formEtransEdit,"textMessageText").Text=="Loading..." && DateTime.Now<dateTimeEnd) {
					Application.DoEvents();
				}
				string shown=WindowRig.Get<RichTextBox>(formEtransEdit,"textMessageText").Text;
				StringAssert.Contains(shown,"xxxxx1234");
				Assert.IsFalse(shown.Contains(SSN) || shown.Contains("19840317"));
				StringAssert.Contains(string.Join("\n",(string[])typeof(FormEtransEdit).GetMethod("GetLinesPrint",FLAGS)!.Invoke(formEtransEdit,null)!),"34*"+SSN);
			});
			foreach((string file,int count) in new[] { ("FormEtrans835Edit.cs",1),("FormEtrans277Edit.cs",1),("FormEtrans270Edit.cs",2) }) {
				string source=File.ReadAllText(TestDb.FindRepoFile(Path.Combine("OpenPmsDental","Forms",file)));
				Assert.AreEqual(count,Regex.Matches(source,@"new MessageShown\((MessageText835,IsReadThroughApi \? null : EtransCur|_msgText(Ack)?,EtransCur)[,)]").Count,file);
				Assert.IsFalse(source.Contains("new MsgBoxCopyPaste(_") || source.Contains("new MsgBoxCopyPaste(MessageText"),file);
			}
		}
		#endregion The payer's messages (ERA)

		///<summary>Show XML of a document that the program makes: the box without the two, its Print with them.</summary>
		[TestMethod]
		public void ShowXml_OfAMadeDocument_HidesBoth_AndPrintsThem() {
			SignInWithoutTheRights();
			const string XML="<ClinicalDocument xmlns=\"urn:hl7-org:v3\"><recordTarget><patientRole><id extension=\"000451234\" root=\"2.16.840.1.113883.4.1\"/><patient><birthTime value=\"19840317\"/></patient></patientRole></recordTarget></ClinicalDocument>";
			WindowRig.Run(() => {
				using CodeBase.MsgBoxCopyPaste msgBoxCopyPaste=FormEhrSummaryOfCare.MakeXmlBox(XML);
				Assert.IsFalse(msgBoxCopyPaste.textMain.Text.Contains("000451234") || msgBoxCopyPaste.textMain.Text.Contains("19840317"),msgBoxCopyPaste.textMain.Text);
				StringAssert.Contains(msgBoxCopyPaste.textMain.Text,"nullFlavor=\"MSK\"");
				Assert.AreEqual(XML,msgBoxCopyPaste.TextPrint);
			});
		}

		#region Audit Trail
		///<summary>Each wording the program and the OpenPMS API write.</summary>
		[TestMethod]
		public void AuditTrail_EachWording_IsMasked() {
			string changed=Patients.GetBirthdateChangeLogText(_patient.Birthdate,new DateTime(1984,12,31));
			foreach((string text,string shown) in new[] {
				(changed,"Patient birthdate changed from 'x/xx/xxxx' to 'xx/xx/xxxx'"),
				(Patients.GetBirthdateChangeLogText(DateTime.MinValue,_patient.Birthdate),"Patient birthdate changed from '' to 'x/xx/xxxx'"),
				("sampleuser imported Jane Sample. The following fields were changed: \r\nBirthdate changed from '3/17/1984' to '3/18/1984'\r\nCity changed from 'Oldtown 1' to 'Newtown 2'\r\n",
					"sampleuser imported Jane Sample. The following fields were changed: \r\nBirthdate changed from 'x/xx/xxxx' to 'x/xx/xxxx'\r\nCity changed from 'Oldtown 1' to 'Newtown 2'\r\n"),
				("City changed from 'a' to 'b'\r\nBirthdate changed from '1984-03-17' to ''","City changed from 'a' to 'b'\r\nBirthdate changed from 'xxxx-xx-xx' to ''"),
				("SSN changed from '000451234' to '000-45-9876'","SSN changed from 'xxx-xx-1234' to 'xxxxxxx9876'"),
				("SSN changed from 'xxx-xx-1234' to 'xxxxxxx9876'","SSN changed from 'xxx-xx-1234' to 'xxxxxxx9876'"),
				("SSN changed","SSN changed") })
			{
				Assert.AreEqual(shown,AuditTrailText.GetShown(text,isBirthdateHidden:true,isSsnHidden:true));
				Assert.AreEqual(text,AuditTrailText.GetShown(text,isBirthdateHidden:false,isSsnHidden:false));
			}
			Assert.AreEqual("",AuditTrailText.GetShown(null,true,true));
		}

		///<summary>By the right alone: the preference masks what has a View, and the Audit Trail has none. What is stored stays, and a query is shown as it was written.</summary>
		[TestMethod]
		public void AuditTrail_ByTheRight_AndWhatIsStoredStays() {
			string text="Patient birthdate changed from '3/17/1984' to '3/18/1984'";
			SignInWithoutTheRights();
			SetPrefs(true,true);
			SecurityLog securityLog=new SecurityLog { PermType=EnumPermType.PatientEdit,LogText=text };
			Assert.AreEqual("Patient birthdate changed from 'x/xx/xxxx' to 'x/xx/xxxx'",AuditTrailText.GetShown(securityLog));
			Assert.AreEqual(text,securityLog.LogText);
			Assert.AreEqual(text,AuditTrailText.GetShown(new SecurityLog { PermType=EnumPermType.UserQuery,LogText=text }));
			_testUser!.Grant(EnumPermType.PatientDOBView);
			Assert.AreEqual(text,AuditTrailText.GetShown(securityLog));
		}
		#endregion Audit Trail

		#region Raw reports
		///<summary>Patients - Raw and Referrals - Raw: the fields a user may not see aren't offered for a condition, each by its own right. An age stays, as every screen shows it.</summary>
		[TestMethod]
		public void ARawReport_OffersNoConditionOnAFieldTheUserMayNotSee() {
			string[] Offered(Func<Form> funcForm) {
				string[] array=null!;
				WindowRig.Run(() => {
					using Form form=funcForm();
					OpenPmsDental.UI.ComboBox comboBox=WindowRig.Get<OpenPmsDental.UI.ComboBox>(form,"DropListFilter");
					array=Enumerable.Range(0,comboBox.Items.Count).Select(x => comboBox.Items.GetTextShowingAt(x)).Where(x => x=="Age" || x=="Birthdate" || x=="Birthday" || x=="SSN" || x=="LName").ToArray();
				});
				return array;
			}
			SignInWithoutTheRights();
			CollectionAssert.AreEqual(new[] { "Age","LName" },Offered(() => new FormRpPatients()));
			CollectionAssert.AreEqual(new[] { "LName" },Offered(() => new FormRpReferrals()));
			_testUser!.Grant(EnumPermType.PatientDOBView);
			CollectionAssert.AreEqual(new[] { "Age","Birthdate","Birthday","LName" },Offered(() => new FormRpPatients()));
			CollectionAssert.AreEqual(new[] { "LName" },Offered(() => new FormRpReferrals()));
			_testUser.Grant(EnumPermType.PatientSSNView);
			CollectionAssert.AreEqual(new[] { "Age","Birthdate","Birthday","LName","SSN" },Offered(() => new FormRpPatients()));
			CollectionAssert.AreEqual(new[] { "LName","SSN" },Offered(() => new FormRpReferrals()));
		}

		///<summary>The page, the paper and the file of Capitation Utilization come from one table. The mask keeps the form in which the number is stored, and the birth date of the patient stays as in other reports.</summary>
		[TestMethod]
		public void CapitationUtilization_MasksTheSubscribersNumberWithoutTheRight_AndKeepsTheBirthdate() {
			DateTime date=new DateTime(2002,4,9);
			string carrierName="Capitation private";
			InsPlan insPlan=InsPlanT.CreateInsPlan(CarrierT.CreateCarrier(carrierName).CarrierNum);
			insPlan.PlanType="c";
			InsPlans.Update(insPlan);
			InsSub insSub=InsSubT.CreateInsSub(_patient.PatNum,insPlan.PlanNum);
			Procedure procedure=ProcedureT.CreateProcedure(_patient,"Z7422",ProcStat.C,"",100,date);
			ClaimProcT.CreateClaimProc(_patient.PatNum,procedure.ProcNum,insPlan.PlanNum,insSub.InsSubNum,date,cps:ClaimProcStatus.CapComplete);
			string Read(bool isMedical) {
				DataRow row=RpCapitation.GetCapitationTable(date,date,carrierName,isMedical).Rows.Cast<DataRow>().Single();
				return row["SSN"]+" "+PIn.Date(row["Birthdate"].ToString()).ToString("M/d/yyyy",System.Globalization.CultureInfo.InvariantCulture);
			}
			SignInWithoutTheRights();
			SetPrefs(false,false);
			foreach((string ssn,string masked) in new[] { ("000-45-1234","xxx-xx-1234"),("1234","xxxx"),("",""),(SSN,"xxxxx1234") }) {
				DataCore.NonQ("UPDATE patient SET SSN='"+POut.String(ssn)+"' WHERE PatNum="+POut.Long(_patient.PatNum));
				foreach(bool isMedical in new[] { true,false }) {
					Assert.AreEqual(masked+" "+DOB,Read(isMedical));
				}
			}
			_testUser!.Grant(EnumPermType.PatientSSNView);
			SetPrefs(true,true);//what the preference masks has a View beside it; a report has none
			Assert.AreEqual(SSN+" "+DOB,Read(false));
		}

		///<summary>However a condition or an order came about, it is refused; the same word in a value, such as a name, is none.</summary>
		[TestMethod]
		public void ARawReport_RefusesAConditionOnAFieldTheUserMayNotSee() {
			SignInWithoutTheRights();
			bool IsAllowed(string sql,out int countMessages) {
				bool isAllowed=false;
				countMessages=WindowRig.Run(() => isAllowed=RawReportFields.IsAllowed(sql)).Count;
				return isAllowed;
			}
			string[] arrayRefused=new[] { "WHERE patient.SSN LIKE '000%'","WHERE patient.City = 'x' OR ssn>'5'","WHERE MONTH(Birthdate) = '3'","WHERE `birthdate`<'1984-01-01'","WHERE City = 'O\\'Brien' AND SSN = '1'","SELECT patient.LName,patient.SSN FROM patient","SELECT referral.SSN SSN_1 FROM patient","WHERE LName LIKE '%x' OR SSN>'5%'","ORDER BY patient.Birthdate","WHERE "+RawReportFields.SQL_AGE+">= 18 ,false) AND patient.Birthdate > '2000-01-01'" };
			foreach(string sql in arrayRefused) {
				Assert.IsFalse(IsAllowed(sql,out int countMessages),sql);
				Assert.AreEqual(1,countMessages,sql);
			}
			foreach(string sql in new[] { "","WHERE patient.LName LIKE '%Ssn%' AND City = 'x\\' OR SSN=1 '","WHERE patient.AddrNote LIKE '%birthdate%'","WHERE FamFinUrgNote = 'it''s his SSN'","WHERE "+RawReportFields.SQL_AGE+">= 18 ,false)" }) {
				Assert.IsTrue(IsAllowed(sql,out _),sql);
			}
			_testUser!.Grant(EnumPermType.PatientDOBView);
			_testUser.Grant(EnumPermType.PatientSSNView);
			foreach(string sql in arrayRefused) {
				Assert.IsTrue(IsAllowed(sql,out _),sql);
			}
		}

		[TestMethod]
		public void AReport_OffersNoColumnTheUserMayNotSee() {
			string[] Offered() {
				List<string> listOffered=new List<string>();
				WindowRig.Run(() => {
					foreach((Func<Form> funcForm,string[] arrayLists,string load) in new (Func<Form>,string[],string)[] {
						(() => new FormRpPatients(),new[] { "listPatientSelect","listReferredToSelect" },""),(() => new FormRpReferrals(),new[] { "listSelect" },""),
						(() => new FormRpConfirm(new long[] { 1 }),new[] { "listSelect","listSelect2" },"FormRpConfirm_Load"),(() => new FormRpRecall(new List<long>()),new[] { "listPatientSelect","listPatientSelect2" },"") })
					{
						using Form form=funcForm();
						if(load!="") {
							WindowRig.Call(form,load);
						}
						foreach(string list in arrayLists) {
							OpenPmsDental.UI.ListBox listBox=WindowRig.Get<OpenPmsDental.UI.ListBox>(form,list);
							List<string> listTexts=Enumerable.Range(0,listBox.Items.Count).Select(x => listBox.Items.GetTextShowingAt(x)).ToList();
							Assert.IsTrue(listTexts.Contains("LName") || listTexts.Contains("Email"));
							listOffered.AddRange(listTexts.Where(x => x=="Birthdate" || x=="SSN").Select(x => form.GetType().Name.Substring(6)+" "+x));
						}
					}
				});
				return listOffered.ToArray();
			}
			SignInWithoutTheRights();
			CollectionAssert.AreEqual(new string[0],Offered());
			_testUser!.Grant(EnumPermType.PatientDOBView);
			CollectionAssert.AreEqual(new[] { "Patients Birthdate","Confirm Birthdate","Recall Birthdate" },Offered());
			_testUser.Grant(EnumPermType.PatientSSNView);
			CollectionAssert.AreEqual(new[] { "Patients Birthdate","Patients SSN","Patients SSN","Referrals SSN","Confirm Birthdate","Confirm SSN","Recall Birthdate","Recall SSN" },Offered());
			foreach(string file in new[] { "FormRpPatients.cs","FormRpReferrals.cs","FormRpConfirm.cs","FormRpRecall.cs" }) {
				string source=File.ReadAllText(TestDb.FindRepoFile(Path.Combine("OpenPmsDental","Forms Reports",file)));
				Assert.IsTrue(Regex.IsMatch(source,@"if\(!RawReportFields\.IsAllowed\([^{]*\{[^}]*return;\s*\}\s*(ReportSimpleGrid report=|FormUserQuery2=|if\(ReportRuns\.IsByApi\()"),file);
			}
		}
		#endregion Raw reports

		#region Outstanding Insurance Claims
		///<summary>The one window that shows birth dates whole to a user without the right (owner, 2026-12-28): in its list, in the boxes below it, on paper and in the file, with no View and no line in the Audit Trail.</summary>
		[TestMethod]
		public void OutstandingInsuranceClaims_ShowsBothBirthDatesWhole_WithoutTheRight() {
			string carrierName="Example Mutual "+Guid.NewGuid().ToString("N").Substring(0,8);
			InsPlan insPlan=InsPlanT.CreateInsPlan(CarrierT.CreateCarrier(carrierName).CarrierNum);
			Patient patientSubscriber=PatientT.CreatePatient(lName:"Sample",fName:"Pat",birthDate:new DateTime(1951,2,3));
			InsSub insSub=InsSubT.CreateInsSub(patientSubscriber.PatNum,insPlan.PlanNum);
			DateTime dateSent=DateTime.Today.AddDays(-60);
			Claims.Insert(new Claim { PatNum=_patient.PatNum,PlanNum=insPlan.PlanNum,InsSubNum=insSub.InsSubNum,ClaimStatus="S",ClaimType="P",DateService=dateSent,DateSent=dateSent,DateSentOrig=dateSent,ClaimFee=100 });
			SignInWithoutTheRights();
			SetPrefs(true,true);
			(string shown,string file,string page) readWithout=ReadOutstanding(carrierName);
			Assert.AreEqual(DOB+" 2/3/1951|"+DOB+" 2/3/1951",readWithout.shown,"The list and the boxes.");
			StringAssert.Contains(readWithout.file,DOB+"\t2/3/1951");
			_testUser!.Grant(EnumPermType.PatientDOBView);
			SetPrefs(false,false);
			Assert.AreEqual(readWithout,ReadOutstanding(carrierName),"The same for a user with the right, on paper too.");
			Assert.AreEqual(0,GetViewLines().Count);
		}

		private static (string shown,string file,string page) ReadOutstanding(string carrierName) {
			(string shown,string file,string page) read=("","","");
			try {
				foreach(string internalName in new[] { "PatDOB","SubDOB" }) {
					DisplayFields.Insert(new DisplayField { InternalName=internalName,Description="",ColumnWidth=80,ItemOrder=internalName=="PatDOB" ? 0 : 1,Category=DisplayFieldCategory.OutstandingInsReport });
				}
				DisplayFields.RefreshCache();
				WindowRig.Run(() => {
					using FormRpOutstandingIns formRpOutstandingIns=new FormRpOutstandingIns();
					void Invoke(string method,params object?[] arrayArgs) => typeof(FormRpOutstandingIns).GetMethod(method,FLAGS)!.Invoke(formRpOutstandingIns,arrayArgs);
					WindowRig.Call(formRpOutstandingIns,"FormRpOutIns_Load");
					WindowRig.Get<Control>(formRpOutstandingIns,"textCarrier").Text=carrierName;
					GridOD gridOD=WindowRig.Get<GridOD>(formRpOutstandingIns,"gridMain");
					Invoke("dateRangePicker_CalendarSelectionChanged",null,EventArgs.Empty);//it reads the claims again
					Assert.AreEqual(1,gridOD.ListGridRows.Count);
					Assert.IsFalse(gridOD.ListGridRows[0].Cells.Any(x => x is GridCellPatientField),"There is nothing to view.");
					gridOD.SetSelected(0,true);
					WindowRig.Call(formRpOutstandingIns,"RefreshSelectedInfo");
					TextBox textPatDOB=WindowRig.Get<TextBox>(formRpOutstandingIns,"textPatDOB");
					TextBox textSubscriberDOB=WindowRig.Get<TextBox>(formRpOutstandingIns,"textSubscriberDOB");
					Assert.AreEqual(0,textPatDOB.Controls.Count+textSubscriberDOB.Controls.Count,"No View in the boxes.");
					read.shown=GetTexts(gridOD)+"|"+textPatDOB.Text+" "+textSubscriberDOB.Text;
					using StringWriter stringWriter=new StringWriter();
					Invoke("WriteExport",stringWriter);
					read.file=stringWriter.ToString();
					gridOD.SetAll(false);
					using Bitmap bitmap=new Bitmap(1100,850);
					Graphics graphics=Graphics.FromImage(bitmap);//the window disposes it
					graphics.Clear(Color.White);
					Invoke("pd_PrintPage",formRpOutstandingIns,
						new PrintPageEventArgs(graphics,new Rectangle(25,50,1050,750),new Rectangle(0,0,1100,850),new PageSettings(new PrinterSettings())));
					using MemoryStream memoryStream=new MemoryStream();
					bitmap.Save(memoryStream,System.Drawing.Imaging.ImageFormat.Bmp);
					read.page=Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(memoryStream.ToArray()));
				});
			}
			finally {
				DataCore.NonQ("DELETE FROM displayfield WHERE Category="+POut.Int((int)DisplayFieldCategory.OutstandingInsReport));
				DisplayFields.RefreshCache();
			}
			return read;
		}
		#endregion Outstanding Insurance Claims

		#region Every other screen
		private static readonly string[] _arrayWhole=new[] {
			//paper and files
			"FormClaimPrint.cs","FormEhrSummaryOfCare.cs","FormMedical.cs","FormPerio.cs","ControlChart.cs","ControlTreat.cs","ControlImageDisplay.cs",
			//a choice of the right patient or of the patient's own answers: the capture banner, merging, an insurance company's member, a new family
			"ControlCameraSession.cs","FormPatientMerge.cs","FormEtrans834Preview.cs","FrmPatientAddAll.xaml.cs",
			//not a patient's, or whole only for the program: a provider's, an anonymous screening's, what the import compares, the title with the right
			"FormProvEdit.cs","FormScreenEdit.cs","FormSheetImport.cs","PatientL.cs",
			//a report in a window of its own: whole for whoever may run it, as every fixed report (owner, 2026-12-28)
			"FormRpOutstandingIns.cs" };

		///<summary>A screen shows a birth date through PatientFieldShown or Patients.GetBirthdateShown. One that writes the date itself is on the list above, with the reason.</summary>
		[TestMethod]
		public void NoScreen_WritesABirthDateByItself() {
			string root=Path.GetDirectoryName(TestDb.FindRepoFile("CLAUDE.md"))!;
			List<string> listFound=new List<string>();
			foreach(string folder in new[] { "OpenPmsDental","WpfControlsOD","CentralManager" }) {
				foreach(string path in Directory.EnumerateFiles(Path.Combine(root,folder),"*.cs",SearchOption.AllDirectories)) {
					if(path.Contains("\\obj\\") || path.Contains("\\bin\\") || path.Contains("\\Bridges\\") || _arrayWhole.Contains(Path.GetFileName(path))) {
						continue;
					}
					if(Regex.IsMatch(File.ReadAllText(path),@"(Birthdate|DOB)\.ToShortDateString\(\)")) {
						listFound.Add(Path.GetFileName(path));
					}
				}
			}
			Assert.AreEqual("",string.Join(", ",listFound));
		}

		///<summary>The number in the family's list and in Select Patient was masked by the preference only, so a practice that masks for some users showed it to all.</summary>
		[TestMethod]
		public void FamilyAndSelectPatient_AskForTheRightToo() {
			foreach((string folder,string file) in new[] { (Path.Combine("OpenPmsDental","Main Modules"),"ControlFamily.cs"),(Path.Combine("WpfControlsOD","Frms"),"FrmPatientSelect.xaml.cs") }) {
				string source=File.ReadAllText(TestDb.FindRepoFile(Path.Combine(folder,file)));
				StringAssert.Contains(source,"Patients.IsSsnHidden()",file);
				Assert.IsFalse(Regex.IsMatch(source,@"SSNFormatHelper\([^\r\n]*PrefName\.PatientSSNMasked"),file);
			}
		}
		#endregion Every other screen
	}
}
