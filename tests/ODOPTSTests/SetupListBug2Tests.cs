// BUGS-SETUP: the bugs of docs/specs/api-setup-lists-2.md (section 9) that are fixed in the program, on this run's scratch database (ScratchDb) with
// made-up rows. Windows are built in memory and never shown; only paths without a message box are driven.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Data;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Windows.Forms;
using CodeBase;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDentalBusiness;
using UnitTestsCore;

namespace ODOPTSTests {
	[TestClass]
	public class SetupListBug2Tests {
		[TestInitialize]
		public void TestInitialize() {
			ScratchDb.Begin();
			Cache.Refresh(InvalidType.Programs,InvalidType.ProcCodes);
		}

		///<summary>Add, then Delete, in Requirements Needed: the new requirement is given up. The window said OK without a requirement, and the list stopped with an error.</summary>
		[TestMethod]
		public void ANewRequirement_Deleted_IsACancel() {
			SetupBugKit.RunSta(() => {
				using FormReqNeededEdit formReqNeededEdit=new FormReqNeededEdit { ReqNeededCur=new ReqNeeded { Descript="" },IsNew=true };
				SetupBugKit.Call(formReqNeededEdit,"butDelete_Click");
				Assert.AreEqual(DialogResult.Cancel,formReqNeededEdit.DialogResult);
				Assert.IsNotNull(formReqNeededEdit.ReqNeededCur);
			});
		}

		///<summary>A trigger of a recall type whose procedure code is gone: the list and the window open and say so, and the trigger can be taken away there. Both stopped with "Missing codenum".</summary>
		[TestMethod]
		public void ARecallType_WithACodeThatIsGone_IsShown() {
			long recallTypeNum=0;
			try {
				DataCore.NonQ("INSERT INTO recalltype (Description,DefaultInterval,TimePattern,Procedures,AppendToSpecial) VALUES ('Sample recall',0,'','',0)");
				recallTypeNum=PIn.Long(DataCore.GetScalar("SELECT MAX(RecallTypeNum) FROM recalltype"));
				DataCore.NonQ("INSERT INTO recalltrigger (RecallTypeNum,CodeNum) VALUES ("+POut.Long(recallTypeNum)+",987654321)");
				RecallTypes.RefreshCache();
				RecallTriggers.RefreshCache();
				SetupBugKit.RunSta(() => {
					using FormRecallTypes formRecallTypes=new FormRecallTypes();
					_=formRecallTypes.Handle;//as when the program shows it: without the OpenPMS API, Load leaves a message for later
					SetupBugKit.Call(formRecallTypes,"FormRecallTypes_Load");
					OpenPmsDental.UI.GridOD gridMain=AccessRig.Get<OpenPmsDental.UI.GridOD>(formRecallTypes,"gridMain");
					Assert.IsTrue(gridMain.ListGridRows.Any(x => x.Cells[0].Text=="Sample recall" && x.Cells[2].Text=="(missing code)"));
					using FormRecallTypeEdit formRecallTypeEdit=new FormRecallTypeEdit { RecallTypeCur=RecallTypes.GetDeepCopy().Single(x => x.RecallTypeNum==recallTypeNum) };
					SetupBugKit.Call(formRecallTypeEdit,"FormRecallTypeEdit_Load");
				});
			}
			finally {
				DataCore.NonQ("DELETE FROM recalltrigger WHERE RecallTypeNum="+POut.Long(recallTypeNum));
				DataCore.NonQ("DELETE FROM recalltype WHERE RecallTypeNum="+POut.Long(recallTypeNum));
				RecallTypes.RefreshCache();
				RecallTriggers.RefreshCache();
			}
		}

		#region Program links (1, 6, 12, 13)
		private static ProgramProperty InsertProperty(string propertyDesc,string value,bool isMasked,bool isHighSecurity) {
			ProgramProperty programProperty=new ProgramProperty { ProgramNum=Programs.GetProgramNum(ProgramName.XDR),PropertyDesc=propertyDesc,PropertyValue=value,
				ComputerName="",IsMasked=isMasked,IsHighSecurity=isHighSecurity };
			ProgramProperties.Insert(programProperty);
			ProgramProperties.RefreshCache();
			return programProperty;
		}

		private static void DeleteProperty(ProgramProperty programProperty) {
			DataCore.NonQ("DELETE FROM programproperty WHERE ProgramPropertyNum="+POut.Long(programProperty.ProgramPropertyNum));
			ProgramProperties.RefreshCache();
		}

		///<summary>Opens the generic property window, types a value and saves.</summary>
		private static void EditProperty(ProgramProperty programProperty,string valueNew) {
			SetupBugKit.RunSta(() => {
				using FormProgramProperty formProgramProperty=new FormProgramProperty(ProgramProperties.IsStoredEncrypted(programProperty));
				formProgramProperty.ProgramPopertyCur=programProperty.Copy();
				SetupBugKit.Call(formProgramProperty,"FormProgramProperty_Load");
				SetupBugKit.Get<Control>(formProgramProperty,"textValue").Text=valueNew;
				SetupBugKit.Call(formProgramProperty,"butSave_Click");
				Assert.AreEqual(DialogResult.OK,formProgramProperty.DialogResult);
			});
		}

		[TestMethod]
		public void HighSecurityProperty_KeepsItsFlagWhenItsValueIsSaved() {
			ProgramProperty programProperty=InsertProperty("Synthetic Key","old",false,true);
			try {
				EditProperty(programProperty,"new");
				DataRow dataRow=DataCore.GetTable("SELECT PropertyValue,IsHighSecurity FROM programproperty WHERE ProgramPropertyNum="
					+POut.Long(programProperty.ProgramPropertyNum)).Rows[0];
				Assert.AreEqual("new",dataRow["PropertyValue"].ToString());
				Assert.IsTrue(PIn.Bool(dataRow["IsHighSecurity"].ToString()),"Else no permission is asked for it from then on.");
			}
			finally {
				DeleteProperty(programProperty);
			}
		}

		[TestMethod]
		public void EncryptedPropertyNotNamedAPassword_IsEncryptedAgain() {
			Assert.IsTrue(Secrets.Encrypt("old token",out string encrypted));
			ProgramProperty programProperty=InsertProperty("Synthetic Token",encrypted,true,true);
			try {
				EditProperty(programProperty,"new token");
				string stored=SetupBugKit.Scalar("SELECT PropertyValue FROM programproperty WHERE ProgramPropertyNum="+POut.Long(programProperty.ProgramPropertyNum));
				Assert.IsTrue(Secrets.IsEncrypted(stored),stored);
				Assert.IsTrue(Secrets.Decrypt(stored,out string plain));
				Assert.AreEqual("new token",plain);
			}
			finally {
				DeleteProperty(programProperty);
			}
		}

		[TestMethod]
		public void NewProgramLink_KeepsThePathOverrideOfThisComputer() {
			string name=SetupBugKit.NewName("Synthetic link ");
			SetupBugKit.RunSta(() => {
				using FormProgramLinkEdit formProgramLinkEdit=new FormProgramLinkEdit();
				formProgramLinkEdit.IsNew=true;
				formProgramLinkEdit.ProgramCur=new Program();
				SetupBugKit.Call(formProgramLinkEdit,"FormProgramLinkEdit_Load");
				SetupBugKit.Get<Control>(formProgramLinkEdit,"textProgDesc").Text=name;
				SetupBugKit.Get<Control>(formProgramLinkEdit,"textOverride").Text=@"C:\Synthetic\a.exe";
				SetupBugKit.Call(formProgramLinkEdit,"butSave_Click");
				Assert.AreEqual(DialogResult.OK,formProgramLinkEdit.DialogResult);
			});
			long programNum=PIn.Long(SetupBugKit.Scalar("SELECT ProgramNum FROM program WHERE ProgDesc='"+POut.String(name)+"'"));
			ProgramProperties.RefreshCache();
			string pathOverride=ProgramProperties.GetLocalPathOverrideForProgram(programNum);
			string count=SetupBugKit.Scalar("SELECT COUNT(*) FROM programproperty WHERE ProgramNum=0");
			DataCore.NonQ("DELETE FROM programproperty WHERE ProgramNum IN(0,"+POut.Long(programNum)+")");
			DataCore.NonQ("DELETE FROM program WHERE ProgramNum="+POut.Long(programNum));
			Cache.Refresh(InvalidType.Programs);
			Assert.AreEqual(@"C:\Synthetic\a.exe",pathOverride);
			Assert.AreEqual("0",count);
		}

		///<summary>Hide for Clinics on a link that is only being added: it has no number yet, so the choice is stored with it and not for the number 0.</summary>
		[TestMethod]
		public void NewProgramLink_KeepsTheClinicsItsButtonIsHiddenFor() {
			string name=SetupBugKit.NewName("Synthetic link ");
			SetupBugKit.RunSta(() => {
				using FormProgramLinkEdit formProgramLinkEdit=new FormProgramLinkEdit();
				formProgramLinkEdit.IsNew=true;
				formProgramLinkEdit.ProgramCur=new Program();
				SetupBugKit.Call(formProgramLinkEdit,"FormProgramLinkEdit_Load");
				SetupBugKit.Get<Control>(formProgramLinkEdit,"textProgDesc").Text=name;
				typeof(FormProgramLinkEdit).GetField("_listClinicNumsHiddenNew",System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance)!.SetValue(formProgramLinkEdit,new List<long> { 0 });
				SetupBugKit.Call(formProgramLinkEdit,"butSave_Click");
				Assert.AreEqual(DialogResult.OK,formProgramLinkEdit.DialogResult);
			});
			string programNum=SetupBugKit.Scalar("SELECT ProgramNum FROM program WHERE ProgDesc='"+POut.String(name)+"'");
			string count=SetupBugKit.Scalar("SELECT COUNT(*) FROM programproperty WHERE ClinicNum=0 AND PropertyDesc='"+POut.String(ProgramProperties.PropertyDescs.ClinicHideButton)+"' AND ProgramNum="+programNum);
			string countNone=SetupBugKit.Scalar("SELECT COUNT(*) FROM programproperty WHERE ProgramNum=0");
			DataCore.NonQ("DELETE FROM programproperty WHERE ProgramNum IN(0,"+programNum+")");
			DataCore.NonQ("DELETE FROM program WHERE ProgramNum="+programNum);
			Cache.Refresh(InvalidType.Programs);
			Assert.AreEqual(("1","0"),(count,countNone));
		}

		[TestMethod]
		public void XChargeAuthKey_IsStoredEncrypted_AndAPlainOneIsStillRead() {
			const string key="0123456789abcdef0123456789ABCDEF";
			List<ProgramProperty> listProgramProperties=new List<ProgramProperty> {
				new ProgramProperty { PropertyDesc="AuthKey",PropertyValue=key,ClinicNum=0 },
				new ProgramProperty { PropertyDesc="AuthKey",PropertyValue="",ClinicNum=2 },
				new ProgramProperty { PropertyDesc="AuthKey",PropertyValue="odv2e$unreadable",ClinicNum=3 },
				new ProgramProperty { PropertyDesc="XWebID",PropertyValue="123456789012",ClinicNum=0 },
			};
			ProgramProperties.DecryptXChargeAuthKeys(listProgramProperties);
			Assert.AreEqual(key,listProgramProperties[0].PropertyValue,"Open Dental's plain value.");
			Assert.IsTrue(ProgramProperties.TryEncryptXChargeAuthKeys(listProgramProperties));
			Assert.IsTrue(Secrets.IsEncrypted(listProgramProperties[0].PropertyValue));
			Assert.IsTrue(listProgramProperties[0].IsMasked);
			Assert.AreEqual("",listProgramProperties[1].PropertyValue);
			Assert.AreEqual("odv2e$unreadable",listProgramProperties[2].PropertyValue,"One that cannot be read is kept.");
			Assert.AreEqual("123456789012",listProgramProperties[3].PropertyValue);
			Assert.AreEqual(key,OpenPmsDentalBusiness.VendorDirect.SecretValue.ReadOrBlank(listProgramProperties[0].PropertyValue,
				OpenPmsDentalBusiness.VendorDirect.LegacyPolicy.AcceptPlaintext),"As GetXWebCreds reads it.");
			string stored=listProgramProperties[0].PropertyValue;
			Assert.IsTrue(ProgramProperties.TryEncryptXChargeAuthKeys(listProgramProperties));
			Assert.AreEqual(stored,listProgramProperties[0].PropertyValue,"Never encrypted twice.");
			ProgramProperties.DecryptXChargeAuthKeys(listProgramProperties);
			Assert.AreEqual(key,listProgramProperties[0].PropertyValue);
		}

		///<summary>A user restricted to clinics works in the second of theirs, and no tool bar button is left: the window opens, on that clinic.</summary>
		[TestMethod]
		public void XdrSetup_OpensOnTheUsersClinic_AlsoWithoutAToolBarButton() {
			string prefClinicsOld=ScratchDb.GetPrefRaw("EasyNoClinics");
			long programNum=Programs.GetProgramNum(ProgramName.XDR);
			long clinicNumWas=Clinics.ClinicNum;
			ScratchDb.SetPrefRaw("EasyNoClinics","0");
			Clinic clinicA=ClinicT.CreateClinic(SetupBugKit.NewName("A "));
			Clinic clinicB=ClinicT.CreateClinic(SetupBugKit.NewName("B "));
			Clinics.RefreshCache();
			long userGroupNum=UserGroupT.CreateUserGroup(SetupBugKit.NewName("Group "));
			Userod userod=UserodT.CreateUser(userGroupNumbers:new List<long> { userGroupNum },clinicNum:clinicB.ClinicNum,isClinicIsRestricted:true);
			UserClinics.Insert(new UserClinic(clinicA.ClinicNum,userod.UserNum));
			UserClinics.Insert(new UserClinic(clinicB.ClinicNum,userod.UserNum));
			UserClinics.RefreshCache();
			DataTable tableButtons=DataCore.GetTable("SELECT * FROM toolbutitem WHERE ProgramNum="+POut.Long(programNum));
			DataCore.NonQ("DELETE FROM toolbutitem WHERE ProgramNum="+POut.Long(programNum));
			ToolButItems.RefreshCache();
			try {
				Security.CurUser=userod;
				SetupBugKit.RunSta(() => {
					Clinics.SetClinicNum(clinicB.ClinicNum);
					using FormXDRSetup formXDRSetup=new FormXDRSetup();
					SetupBugKit.Call(formXDRSetup,"FormXDRSetup_Load");
					Assert.AreEqual(clinicB.ClinicNum,SetupBugKit.Get<long>(formXDRSetup,"_clinicNum"));
				});
			}
			finally {
				Clinics.SetClinicNum(clinicNumWas);
				foreach(DataRow dataRow in tableButtons.Rows) {
					DataCore.NonQ("INSERT INTO toolbutitem (ProgramNum,ToolBar,ButtonText) VALUES ("+POut.Long(programNum)+","+dataRow["ToolBar"]+",'"
						+POut.String(dataRow["ButtonText"].ToString()!)+"')");
				}
				DataCore.NonQ("DELETE FROM userclinic WHERE UserNum="+POut.Long(userod.UserNum));
				DataCore.NonQ("DELETE FROM clinic WHERE ClinicNum IN("+POut.Long(clinicA.ClinicNum)+","+POut.Long(clinicB.ClinicNum)+")");
				ScratchDb.SetPrefRaw("EasyNoClinics",prefClinicsOld??"1");
				Cache.Refresh(InvalidType.ToolButsAndMounts,InvalidType.UserClinics,InvalidType.Providers);
				Clinics.RefreshCache();
			}
		}
		#endregion Program links

		#region Patient and appointment fields (2, 4, 5)
		[TestMethod]
		public void CareCreditField_OnlyTheLastOfItsTypeIsKept() {
			DataTable tableOld=DataCore.GetTable("SELECT PatFieldDefNum FROM patfielddef WHERE FieldType="+POut.Int((int)PatFieldType.CareCreditStatus)+" AND IsHidden=0");
			string listNumsOld=string.Join(",",tableOld.Rows.Cast<DataRow>().Select(x => x[0].ToString()).Append("0"));
			DataCore.NonQ("UPDATE patfielddef SET IsHidden=1 WHERE PatFieldDefNum IN("+listNumsOld+")");
			PatFieldDef patFieldDefA=new PatFieldDef { FieldName=SetupBugKit.NewName("CC "),FieldType=PatFieldType.CareCreditStatus,PickList="" };
			PatFieldDef patFieldDefB=new PatFieldDef { FieldName=SetupBugKit.NewName("CC "),FieldType=PatFieldType.CareCreditStatus,PickList="" };
			PatFieldDefs.Insert(patFieldDefA);
			PatFieldDefs.Insert(patFieldDefB);
			PatFieldDefs.RefreshCache();
			bool isLastOfTwo=PatFieldDefs.IsLastOfCareCreditType(patFieldDefA);
			PatFieldDefs.Delete(patFieldDefB);
			PatFieldDefs.RefreshCache();
			bool isLastOfOne=PatFieldDefs.IsLastOfCareCreditType(patFieldDefA);
			bool isLastText=PatFieldDefs.IsLastOfCareCreditType(new PatFieldDef { PatFieldDefNum=-1,FieldType=PatFieldType.Text });
			PatFieldDefs.Delete(patFieldDefA);
			DataCore.NonQ("UPDATE patfielddef SET IsHidden=0 WHERE PatFieldDefNum IN("+listNumsOld+")");
			PatFieldDefs.RefreshCache();
			Assert.IsFalse(isLastOfTwo,"Another one of the type exists.");
			Assert.IsTrue(isLastOfOne);
			Assert.IsFalse(isLastText);
		}

		[TestMethod]
		public void PatientFieldName_BlankOrTakenIsRefused_AlsoForANewField() {
			PatFieldDef patFieldDef=new PatFieldDef { FieldName=SetupBugKit.NewName("Hobby "),FieldType=PatFieldType.Text,PickList="" };
			PatFieldDefs.Insert(patFieldDef);
			PatFieldDefs.RefreshCache();
			string problemTaken=PatFieldDefs.GetNameProblem(patFieldDef.FieldName.ToUpper(),0);
			string problemBlank=PatFieldDefs.GetNameProblem(" ",0);
			string problemOwn=PatFieldDefs.GetNameProblem(patFieldDef.FieldName.ToUpper(),patFieldDef.PatFieldDefNum);
			PatFieldDefs.Delete(patFieldDef);
			PatFieldDefs.RefreshCache();
			StringAssert.Contains(problemTaken,"being used");
			StringAssert.Contains(problemBlank,"enter a field name");
			Assert.AreEqual("",problemOwn);
		}

		[TestMethod]
		public void AppointmentFieldsClosed_AnotherComputersFieldAndChangeStay() {
			ApptFieldDef apptFieldDefA=new ApptFieldDef { FieldName=SetupBugKit.NewName("A "),FieldType=ApptFieldType.Text,PickList="",ItemOrder=0 };
			ApptFieldDefs.Insert(apptFieldDefA);
			ApptFieldDef apptFieldDefB=new ApptFieldDef { FieldName=SetupBugKit.NewName("B "),FieldType=ApptFieldType.Text,PickList="",ItemOrder=1 };
			string nameChanged=SetupBugKit.NewName("Changed ");
			try {
				SetupBugKit.RunSta(() => {
					using FormApptFieldDefs formApptFieldDefs=new FormApptFieldDefs();
					SetupBugKit.Call(formApptFieldDefs,"FormApptFieldDefs_Load");
					//Another computer, while the window is open.
					ApptFieldDefs.Insert(apptFieldDefB);
					DataCore.NonQ("UPDATE apptfielddef SET FieldName='"+POut.String(nameChanged)+"' WHERE ApptFieldDefNum="+POut.Long(apptFieldDefA.ApptFieldDefNum));
					SetupBugKit.Call(formApptFieldDefs,"FormApptFieldDefs_FormClosing_1");
				});
				Assert.AreEqual("1",SetupBugKit.Scalar("SELECT COUNT(*) FROM apptfielddef WHERE ApptFieldDefNum="+POut.Long(apptFieldDefB.ApptFieldDefNum)));
				Assert.AreEqual(nameChanged,SetupBugKit.Scalar("SELECT FieldName FROM apptfielddef WHERE ApptFieldDefNum="+POut.Long(apptFieldDefA.ApptFieldDefNum)));
			}
			finally {
				DataCore.NonQ("DELETE FROM apptfielddef WHERE ApptFieldDefNum IN("+POut.Long(apptFieldDefA.ApptFieldDefNum)+","+POut.Long(apptFieldDefB.ApptFieldDefNum)+")");
				ApptFieldDefs.RefreshCache();
			}
		}

		[TestMethod]
		public void AppointmentFieldOrder_IsWrittenWhereItChanged() {
			ApptFieldDef apptFieldDef=new ApptFieldDef { FieldName=SetupBugKit.NewName("A "),FieldType=ApptFieldType.Text,PickList="",ItemOrder=3 };
			ApptFieldDefs.Insert(apptFieldDef);
			apptFieldDef.ItemOrder=4;
			bool isChanged=ApptFieldDefs.UpdateItemOrders(new List<ApptFieldDef> { apptFieldDef });
			bool isChangedAgain=ApptFieldDefs.UpdateItemOrders(new List<ApptFieldDef> { apptFieldDef });
			string itemOrder=SetupBugKit.Scalar("SELECT ItemOrder FROM apptfielddef WHERE ApptFieldDefNum="+POut.Long(apptFieldDef.ApptFieldDefNum));
			DataCore.NonQ("DELETE FROM apptfielddef WHERE ApptFieldDefNum="+POut.Long(apptFieldDef.ApptFieldDefNum));
			Assert.IsTrue(isChanged);
			Assert.IsFalse(isChangedAgain);
			Assert.AreEqual("4",itemOrder);
		}
		#endregion Patient and appointment fields

		#region Default lists (10, 11)
		[TestMethod]
		public void DefaultLists_EachCodeAndButtonIsItsOwn() {
			string[] arrayCodes=new[] { "33132","79601","79602","21111","D2161" };
			List<string> listCodesAdded=arrayCodes.Where(x => ProcedureCodeT.AddIfNotPresent(x)).ToList();
			CultureInfo cultureInfo=Thread.CurrentThread.CurrentCulture;
			try {
				Thread.CurrentThread.CurrentCulture=new CultureInfo("en-CA");
				AutoCodes.SetToDefault();
				Cache.Refresh(InvalidType.AutoCodes);
				ProcButtons.SetToDefault();
				Assert.AreEqual("33132",SetupBugKit.Scalar("SELECT procedurecode.ProcCode FROM autocode,autocodeitem,autocodecond,procedurecode "
					+"WHERE autocode.AutoCodeNum=autocodeitem.AutoCodeNum AND autocodeitem.AutoCodeItemNum=autocodecond.AutoCodeItemNum "
					+"AND procedurecode.CodeNum=autocodeitem.CodeNum AND autocode.Description='RCTDifficult' AND autocodecond.Cond="+POut.Int((int)AutoCondition.Molar)));
				Assert.AreEqual("79602",SetupBugKit.Scalar("SELECT procedurecode.ProcCode FROM procbutton,procbuttonitem,procedurecode "
					+"WHERE procbutton.ProcButtonNum=procbuttonitem.ProcButtonNum AND procedurecode.CodeNum=procbuttonitem.CodeNum "
					+"AND procbutton.Description='Post-op Check (other dentist)'"));
				Assert.AreEqual("Amalgam Non-Bonded",SetupBugKit.Scalar("SELECT autocode.Description FROM procbutton,procbuttonitem,autocode "
					+"WHERE procbutton.ProcButtonNum=procbuttonitem.ProcButtonNum AND autocode.AutoCodeNum=procbuttonitem.AutoCodeNum AND procbutton.Description='Amalgam'"));
				Thread.CurrentThread.CurrentCulture=cultureInfo;
				DataCore.NonQ("UPDATE procedurecode SET ProcCode=CONCAT('x',ProcCode) WHERE ProcCode IN('D2140','D2150','D2160')");
				ProcedureCodes.RefreshCache();
				ProcButtonQuicks.SetToDefault();
				Assert.AreEqual("1",SetupBugKit.Scalar("SELECT COUNT(*) FROM procbuttonquick WHERE Description='Amalgam'"),"Its heading, when D2161 is the only amalgam code.");
			}
			finally {
				Thread.CurrentThread.CurrentCulture=cultureInfo;
				DataCore.NonQ("UPDATE procedurecode SET ProcCode=SUBSTRING(ProcCode,2) WHERE ProcCode IN('xD2140','xD2150','xD2160')");
				if(listCodesAdded.Count>0) {
					DataCore.NonQ("DELETE FROM procedurecode WHERE ProcCode IN("+string.Join(",",listCodesAdded.Select(x => "'"+x+"'"))+")");
				}
				ProcedureCodes.RefreshCache();
				AutoCodes.SetToDefault();
				Cache.Refresh(InvalidType.AutoCodes);
				ProcButtons.SetToDefault();
				ProcButtonQuicks.SetToDefault();
				Cache.Refresh(InvalidType.Defs,InvalidType.ProcButtons);
			}
		}
		#endregion Default lists

		#region HL7 (14)
		[TestMethod]
		public void Hl7MessageAndSegmentWithoutAnythingInThem_AreCheckedNotACrash() {
			HL7DefMessage hL7DefMessage=new HL7DefMessage();
			Assert.IsFalse(HL7DefMessages.IsFirstSegmentHeader(hL7DefMessage));
			hL7DefMessage.ListHL7DefSegments=new List<HL7DefSegment>();
			Assert.IsFalse(HL7DefMessages.IsFirstSegmentHeader(hL7DefMessage));
			HL7DefSegment hL7DefSegment=new HL7DefSegment { SegmentName=SegmentNameHL7.MSH };
			hL7DefMessage.ListHL7DefSegments.Add(hL7DefSegment);
			Assert.IsTrue(HL7DefMessages.IsFirstSegmentHeader(hL7DefMessage));
			Assert.AreEqual("",HL7DefSegments.GetHeaderProblem(hL7DefSegment));
			hL7DefSegment.hl7DefFields=new List<HL7DefField> { new HL7DefField { FieldName="messageType",OrdinalPos=7 } };
			StringAssert.Contains(HL7DefSegments.GetHeaderProblem(hL7DefSegment),"position 8");
			hL7DefSegment.ItemOrder=1;
			Assert.AreEqual("",HL7DefSegments.GetHeaderProblem(hL7DefSegment));
		}
		#endregion HL7
	}
}
