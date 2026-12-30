// The owner's six permissions of 2026-12-26 (docs/port-notes/ANS-ACCESS.md): what a user without each can still see, and what they can't do.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using System.Windows.Forms;
using DataConnectionBase;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using UnitTestsCore;
using Api=OpenPmsDentalBusiness.Api;

namespace ODOPTSTests {
	[TestClass]
	public class SixPermissionsTests {
		private static readonly DialogResult[] OK_AND_YES={ DialogResult.OK,DialogResult.Yes };

		[TestInitialize]
		public void Begin() {
			ScratchDb.Begin();
			Cache.Refresh(InvalidType.AllLocal);
		}

		[TestCleanup]
		public void Cleanup() {
			Security.CurUser=Userods.GetUser(1)??new Userod { UserNum=1,UserName="Synthetic" };
		}

		private static void LogInWith(params EnumPermType[] arrayPermTypes) {
			Security.CurUser=AccessRig.NewUser("Synthetic-9",null,AccessRig.NewGroup(arrayPermTypes));
		}

		private static void AssertAsksFor(EnumPermType permType,List<string> listMessages) {
			Assert.IsTrue(listMessages.Any(x => x.Contains("Not authorized") && x.Contains(GroupPermissions.GetDesc(permType))),string.Join(" | ",listMessages));
		}

		private static string Count(string tableAndWhere) {
			return DataCore.GetScalar("SELECT COUNT(*) FROM "+tableAndWhere);
		}

		#region 1. A referral source's communication entries
		///<summary>null: a new source. Returns the entries shown and the grid's title. actionShown runs while the window is open.</summary>
		private static (int count,string title,List<string> listMessages,int countWindows) ShowReferral(Referral? referral,Action<FrmReferralEdit> actionShown) {
			int count=-1;
			string title="";
			int countWindows=0;
			List<string> listMessages=AccessRig.Run(() => {
				FrmReferralEdit frmReferralEdit=new FrmReferralEdit(referral?.Copy()??new Referral()) { IsNew=referral==null };
				frmReferralEdit.Show();
				Form form=AccessRig.Get<Form>(frmReferralEdit,"_formFrame");
				form.Location=new System.Drawing.Point(-10000,-10000);
				Application.DoEvents();
				try {
					WpfControls.UI.Grid grid=AccessRig.Get<WpfControls.UI.Grid>(frmReferralEdit,"gridComm");
					count=grid.ListGridRows.Count;
					title=grid.Title;
					actionShown(frmReferralEdit);
				}
				finally {
					form.Close();
				}
			},OK_AND_YES,form => {
				countWindows++;
				form.Close();
			});
			return (count,title,listMessages,countWindows);
		}

		[TestMethod]
		public void ReferralEntries_AreReadAndChangedWithReferralEditOnly() {
			Referral referral=new Referral { LName=AccessRig.NewName("Sampleton"),FName="Lee" };
			Referrals.Insert(referral);
			Referrals.RefreshCache();
			Commlogs.Insert(new Commlog { ReferralNum=referral.ReferralNum,CommDateTime=DateTime.Now,Note="Asked for a brochure",UserNum=1,CommReferralBehavior=EnumCommReferralBehavior.None });
			void Open(FrmReferralEdit frmReferralEdit) {
				AccessRig.Get<WpfControls.UI.Grid>(frmReferralEdit,"gridComm").SetSelected(0,true);
				AccessRig.Call(frmReferralEdit,"gridComm_CellDoubleClick");
			}
			void Add(FrmReferralEdit frmReferralEdit) {
				AccessRig.Call(frmReferralEdit,"butAddComm_Click");
			}
			LogInWith(EnumPermType.ReferralAdd,EnumPermType.CommlogCreate,EnumPermType.CommlogEdit);
			(int count,string title,List<string> listMessages,int countWindows) result=ShowReferral(referral,Add);
			Assert.AreEqual(0,result.count);
			StringAssert.EndsWith(result.title,"Not authorized");
			AssertAsksFor(EnumPermType.ReferralEdit,result.listMessages);
			Assert.AreEqual(0,result.countWindows);
			LogInWith(EnumPermType.ReferralEdit);
			result=ShowReferral(referral,Add);
			Assert.AreEqual(1,result.count);
			Assert.IsFalse(result.title.Contains("Not authorized"),result.title);
			Assert.AreEqual(1,result.countWindows);
			result=ShowReferral(referral,Open);
			Assert.AreEqual(1,result.countWindows);
			Assert.AreEqual("1",Count("commlog WHERE ReferralNum="+POut.Long(referral.ReferralNum)));
		}

		///<summary>A source that is being added gets its entries from whoever may add it.</summary>
		[TestMethod]
		public void ReferralEntries_OfANewSource_AreAddedWithReferralAddToo() {
			foreach((EnumPermType permType,int countWindowsExpected) in new[] { (EnumPermType.ReferralAdd,1),(EnumPermType.ReferralEdit,1),(EnumPermType.CommlogCreate,0) }) {
				LogInWith(permType);
				(int count,string title,List<string> listMessages,int countWindows) result=ShowReferral(null,x => AccessRig.Call(x,"butAddComm_Click"));
				Assert.AreEqual(countWindowsExpected,result.countWindows,permType.ToString());
				Assert.AreEqual(countWindowsExpected==0,result.title.Contains("Not authorized"),permType.ToString());
			}
		}
		#endregion

		#region 2. A claim's attachments by right-click
		[TestMethod]
		public void ClaimAttachments_ByRightClick_AskClaimView() {
			foreach(Func<Control> funcModule in new Func<Control>[] { () => new ControlAccount(),() => new ControlTreat() }) {
				bool Ask(out List<string> listMessages) {
					bool isAllowed=false;
					listMessages=AccessRig.Run(() => {
						using Control control=funcModule();
						MethodInfo? methodInfo=control.GetType().GetMethod("ValidateRightClickDXC",BindingFlags.Instance|BindingFlags.NonPublic);
						Assert.IsNotNull(methodInfo);
						isAllowed=(bool)methodInfo!.Invoke(control,new object[] { new Claim { ClaimStatus="S" } })!;
					});
					return isAllowed;
				}
				LogInWith(EnumPermType.AccountModule,EnumPermType.TPModule,EnumPermType.ClaimSend);
				Assert.IsFalse(Ask(out List<string> listMessagesWithout));
				AssertAsksFor(EnumPermType.ClaimView,listMessagesWithout);
				LogInWith(EnumPermType.ClaimView);
				Assert.IsTrue(Ask(out List<string> listMessagesWith),string.Join(" | ",listMessagesWith));
			}
		}

		///<summary>Each of the four menu items of both modules asks it: Snip, Select Image, Paste and History.</summary>
		[TestMethod]
		public void ClaimAttachments_EveryMenuItemAsks() {
			foreach(string file in new[] { "ControlAccount.cs","ControlTreat.cs" }) {
				string code=File.ReadAllText(ScratchDb.FindRepoFile(Path.Combine("OpenPmsDental","Main Modules",file)));
				List<string> listOpen=Regex.Split(code,@"\r?\n\t\t(?=private |public |protected |internal )").Where(x => Regex.IsMatch(x,@"new (FormClaimAttachSnipDXC|FormImagePickerDXC|FormClaimAttachPasteDXC|FormClaimAttachHistory)\(")).ToList();
				Assert.IsTrue(listOpen.Count>=4,file+": "+listOpen.Count);
				foreach(string method in listOpen) {
					StringAssert.Contains(method,"if(!ValidateRightClickDXC(",file);
				}
			}
		}
		#endregion

		#region 3. Req in Edit Appointment
		[TestMethod]
		public void AppointmentRequirements_AskWhatChangingTheAppointmentAsks() {
			Patient patient=PatientT.CreatePatient(AccessRig.NewName("Req"));
			long provNum=PrefC.GetLong(PrefName.PracticeDefaultProv);
			Operatory operatory=OperatoryT.CreateOperatory(AccessRig.NewName("Op"),AccessRig.NewName("Op"),provDentist:provNum);
			bool IsReqOn(ApptStatus apptStatus,EnumPermType permType) {
				Appointment appointment=AppointmentT.CreateAppointment(patient.PatNum,DateTime.Today.AddDays(apptStatus==ApptStatus.Complete ? -1 : 1).AddHours(9),operatory.OperatoryNum,provNum,aptStatus:apptStatus);
				LogInWith(EnumPermType.AppointmentsModule,permType);
				bool isOn=false;
				AccessRig.Run(() => {
					using FormApptEdit formApptEdit=new FormApptEdit(appointment.AptNum);
					AccessRig.Call(formApptEdit,"FormApptEdit_Load");
					isOn=AccessRig.Get<Control>(formApptEdit,"butRequirement").Enabled;
				});
				return isOn;
			}
			Assert.IsFalse(IsReqOn(ApptStatus.Scheduled,EnumPermType.AppointmentCompleteEdit));
			Assert.IsTrue(IsReqOn(ApptStatus.Scheduled,EnumPermType.AppointmentEdit));
			Assert.IsFalse(IsReqOn(ApptStatus.Complete,EnumPermType.AppointmentEdit));
			Assert.IsTrue(IsReqOn(ApptStatus.Complete,EnumPermType.AppointmentCompleteEdit));
		}
		#endregion

		#region Custom fields in Edit Appointment
		///<summary>The window of a custom field stores the value by itself, so it opens only for who may save the appointment.</summary>
		[TestMethod]
		public void AppointmentFields_AskWhatSaveAsks() {
			Patient patient=PatientT.CreatePatient(AccessRig.NewName("Field"));
			long provNum=PrefC.GetLong(PrefName.PracticeDefaultProv);
			Operatory operatory=OperatoryT.CreateOperatory(AccessRig.NewName("Op"),AccessRig.NewName("Op"),provDentist:provNum);
			ApptFieldDef apptFieldDef=new ApptFieldDef { FieldName=AccessRig.NewName("Field "),FieldType=ApptFieldType.Text,PickList="",ItemOrder=0 };
			apptFieldDef.ApptFieldDefNum=ApptFieldDefs.Insert(apptFieldDef);
			ApptFieldDefs.RefreshCache();
			try {
				//How many windows opened, and what was said by the double click alone.
				(int countWindows,List<string> listMessages) OpenField(ApptStatus apptStatus,EnumPermType permType) {
					Appointment appointment=AppointmentT.CreateAppointment(patient.PatNum,DateTime.Today.AddDays(apptStatus==ApptStatus.Complete ? -1 : 1).AddHours(9),operatory.OperatoryNum,provNum,aptStatus:apptStatus);
					LogInWith(EnumPermType.AppointmentsModule,permType);
					List<string> listMessagesLoad=AccessRig.Run(() => {
						using FormApptEdit formApptEdit=new FormApptEdit(appointment.AptNum);
						AccessRig.Call(formApptEdit,"FormApptEdit_Load");
					});
					int countWindows=0;
					List<string> listMessages=AccessRig.Run(() => {
						using FormApptEdit formApptEdit=new FormApptEdit(appointment.AptNum);
						AccessRig.Call(formApptEdit,"FormApptEdit_Load");
						GridOD grid=AccessRig.Get<GridOD>(formApptEdit,"gridFields");
						int row=grid.ListGridRows.ToList().FindIndex(x => x.Cells[0].Text==apptFieldDef.FieldName);
						Assert.IsTrue(row>=0,"The field is not in the list.");
						AccessRig.Call(formApptEdit,"gridFields_CellDoubleClick",null,new ODGridClickEventArgs(0,row,MouseButtons.Left));
					},actionWindow:x => countWindows++);
					return (countWindows,listMessages.Skip(listMessagesLoad.Count).ToList());
				}
				foreach((ApptStatus apptStatus,EnumPermType permTypeNeeded,EnumPermType permTypeOther) in new[] {
					(ApptStatus.Scheduled,EnumPermType.AppointmentEdit,EnumPermType.AppointmentCompleteEdit),
					(ApptStatus.Complete,EnumPermType.AppointmentCompleteEdit,EnumPermType.AppointmentEdit) })
				{
					(int countWindows,List<string> listMessages)=OpenField(apptStatus,permTypeOther);
					Assert.AreEqual(0,countWindows,apptStatus+": the field's window opened");
					AssertAsksFor(permTypeNeeded,listMessages);
					(countWindows,listMessages)=OpenField(apptStatus,permTypeNeeded);
					Assert.AreEqual(1,countWindows,apptStatus+": the field's window did not open");
					Assert.AreEqual("",string.Join(" | ",listMessages),apptStatus.ToString());
				}
			}
			finally {
				DataCore.NonQ("DELETE FROM apptfielddef WHERE ApptFieldDefNum="+POut.Long(apptFieldDef.ApptFieldDefNum));
				ApptFieldDefs.RefreshCache();
			}
		}
		#endregion

		#region 4. The import of the Canadian carrier list
		[TestMethod]
		public void CanadianCarrierList_IsImportedWithCarrierCreateOnly() {
			bool IsImportOn(EnumPermType permType) {
				LogInWith(permType);
				bool isOn=false;
				AccessRig.Run(() => {
					using FormCarriers formCarriers=new FormCarriers();
					AccessRig.Call(formCarriers,"FormCarriers_Load");
					isOn=AccessRig.Get<Control>(formCarriers,"butItransUpdateCarriers").Enabled;
				});
				return isOn;
			}
			Assert.IsFalse(IsImportOn(EnumPermType.CarrierEdit));
			Assert.IsTrue(IsImportOn(EnumPermType.CarrierCreate));
		}
		#endregion

		#region 5. EHR measure events
		private static long InsertEvent(long patNum,EhrMeasureEventType ehrMeasureEventType) {
			return EhrMeasureEvents.Insert(new EhrMeasureEvent { PatNum=patNum,EventType=ehrMeasureEventType,DateTEvent=DateTime.Now,MoreInfo="Before" });
		}

		///<summary>The lists of the six EHR windows.</summary>
		[TestMethod]
		public void MeasureEvents_AreDeletedFromTheEhrWindowsWithEhrMeasureEventEditOnly() {
			Patient patient=PatientT.CreatePatient(AccessRig.NewName("Ehr"));
			(Func<Form> funcForm,string load,string grid,EhrMeasureEventType ehrMeasureEventType)[] arrayWindows={
				(() => new FormEhrReminders { PatCur=patient },"FormReminders_Load","gridProvided",EhrMeasureEventType.ReminderSent),
				(() => new FormEhrClinicalSummary { PatCur=patient },"FormClinicalSummary_Load","gridEHRMeasureEvents",EhrMeasureEventType.ClinicalSummaryProvidedToPt),
				(() => new FormEhrElectronicCopy { PatCur=patient },"FormElectronicCopy_Load","gridMain",EhrMeasureEventType.ElectronicCopyProvidedToPt),
				(() => new FormEhrEduResourcesPat { patCur=patient },"FormEduResourcesPat_Load","gridProvided",EhrMeasureEventType.EducationProvided),
				(() => new FormMedicationReconcile { PatientCur=patient },"FormMedicationReconcile_Load","gridReconcileEvents",EhrMeasureEventType.MedicationReconcile),
				(() => new FormEhrSummaryOfCare { PatCur=patient },"FormSummaryOfCare_Load","gridSent",EhrMeasureEventType.SummaryOfCareProvidedToDr),
			};
			foreach((Func<Form> funcForm,string load,string grid,EhrMeasureEventType ehrMeasureEventType) in arrayWindows) {
				long ehrMeasureEventNum=InsertEvent(patient.PatNum,ehrMeasureEventType);
				string name="";
				List<string> Delete() {
					return AccessRig.Run(() => {
						using Form form=funcForm();
						name=form.GetType().Name;
						AccessRig.Call(form,load);
						AccessRig.Get<GridOD>(form,grid).SetSelected(0,true);
						AccessRig.Call(form,"butDelete_Click");
					});
				}
				LogInWith(EnumPermType.ChartModule);
				List<string> listMessages=Delete();
				Assert.AreEqual("1",Count("ehrmeasureevent WHERE EhrMeasureEventNum="+POut.Long(ehrMeasureEventNum)),name);
				AssertAsksFor(EnumPermType.EhrMeasureEventEdit,listMessages);
				LogInWith(EnumPermType.EhrMeasureEventEdit);
				listMessages=Delete();
				Assert.AreEqual("0",Count("ehrmeasureevent WHERE EhrMeasureEventNum="+POut.Long(ehrMeasureEventNum)),name+": "+string.Join(" | ",listMessages));
			}
		}

		///<summary>Its own window opens to look, from Medical, the smoking window and EHR; Save and Delete ask.</summary>
		[TestMethod]
		public void MeasureEvent_IsChangedInItsWindowWithEhrMeasureEventEditOnly() {
			Patient patient=PatientT.CreatePatient(AccessRig.NewName("Ehr"));
			long ehrMeasureEventNum=InsertEvent(patient.PatNum,EhrMeasureEventType.TobaccoUseAssessed);
			List<string> Do(string handler) {
				return AccessRig.Run(() => {
					using FormEhrMeasureEventEdit formEhrMeasureEventEdit=new FormEhrMeasureEventEdit(EhrMeasureEvents.GetPatientData(patient.PatNum).Single());
					AccessRig.Call(formEhrMeasureEventEdit,"FormEhrMeasureEventEdit_Load");
					AccessRig.Get<Control>(formEhrMeasureEventEdit,"textMoreInfo").Text="After";
					AccessRig.Call(formEhrMeasureEventEdit,handler);
				});
			}
			string GetMoreInfo() {
				return AccessRig.Value("ehrmeasureevent","MoreInfo","EhrMeasureEventNum",ehrMeasureEventNum);
			}
			LogInWith(EnumPermType.ChartModule);
			AssertAsksFor(EnumPermType.EhrMeasureEventEdit,Do("butSave_Click"));
			AssertAsksFor(EnumPermType.EhrMeasureEventEdit,Do("butDelete_Click"));
			Assert.AreEqual("Before",GetMoreInfo());
			LogInWith(EnumPermType.EhrMeasureEventEdit);
			Do("butSave_Click");
			Assert.AreEqual("After",GetMoreInfo());
			Do("butDelete_Click");
			Assert.AreEqual("0",Count("ehrmeasureevent WHERE EhrMeasureEventNum="+POut.Long(ehrMeasureEventNum)));
		}
		#endregion

		#region 6. An unfinished insurance payment
		///<summary>An unfinished payment of 100 with one claim attached, whose place in the list isn't stored yet.</summary>
		private static (ClaimPayment claimPayment,long claimNum) NewPartialPayment(DateTime dateCheck) {
			Patient patient=PatientT.CreatePatWithProcAndClaim(DateTime.Today.AddDays(-20),procFee:100);
			long claimNum=PIn.Long(DataCore.GetScalar("SELECT ClaimNum FROM claim WHERE PatNum="+POut.Long(patient.PatNum)));
			ClaimPayment claimPayment=ClaimPaymentT.CreateClaimPayment(dateCheck,100,"1234","","","Example Dental Plan",dateCheck,0,0,0,isPartial:true);
			DataCore.NonQ("UPDATE claim SET ClaimStatus='R' WHERE ClaimNum="+POut.Long(claimNum));
			DataCore.NonQ("UPDATE claimproc SET Status="+POut.Int((int)ClaimProcStatus.Received)+",InsPayAmt=40,PaymentRow=0,ClaimPaymentNum="+POut.Long(claimPayment.ClaimPaymentNum)+" WHERE ClaimNum="+POut.Long(claimNum));
			Assert.AreNotEqual("0",Count("claimproc WHERE ClaimPaymentNum="+POut.Long(claimPayment.ClaimPaymentNum)));
			return (claimPayment,claimNum);
		}

		private static List<string> WithBatch(ClaimPayment claimPayment,Action<FormClaimPayBatch> action,Action<Form>? actionWindow=null) {
			return AccessRig.Run(() => {
				using FormClaimPayBatch formClaimPayBatch=new FormClaimPayBatch(ClaimPayments.GetOne(claimPayment.ClaimPaymentNum));
				formClaimPayBatch.IsFromClaim=true;//as Edit Claim opens it
				AccessRig.Call(formClaimPayBatch,"FormClaimPayEdit_Load");
				action(formClaimPayBatch);
			},OK_AND_YES,actionWindow);
		}

		private static string GetPaymentRow(ClaimPayment claimPayment) {
			return DataCore.GetScalar("SELECT MAX(PaymentRow) FROM claimproc WHERE ClaimPaymentNum="+POut.Long(claimPayment.ClaimPaymentNum));
		}

		[TestMethod]
		public void PartialPayment_IsChangedWithInsPayCreateOrInsPayEdit_AndOthersCanLook() {
			(ClaimPayment claimPayment,long claimNum)=NewPartialPayment(DateTime.Today);
			string GetOn(params EnumPermType[] arrayPermTypes) {
				LogInWith(arrayPermTypes);
				string on="";
				WithBatch(claimPayment,formClaimPayBatch => {
					Assert.AreEqual(1,AccessRig.Get<GridOD>(formClaimPayBatch,"gridAttached").ListGridRows.Count,"who may look sees the claim");
					on=string.Join(" ",new[] { "butDelete","butAttach","butDetach" }.Where(x => AccessRig.Get<Control>(formClaimPayBatch,x).Enabled));
				});
				return on;
			}
			Assert.AreEqual("",GetOn(EnumPermType.ClaimView));
			Assert.AreEqual("0",GetPaymentRow(claimPayment),"looking writes nothing");
			Assert.AreEqual("butDelete butAttach butDetach",GetOn(EnumPermType.ClaimView,EnumPermType.InsPayCreate));
			Assert.AreEqual("1",GetPaymentRow(claimPayment));
			Assert.AreEqual("butDelete butAttach butDetach",GetOn(EnumPermType.ClaimView,EnumPermType.InsPayEdit));
		}

		///<summary>Edit insurance payments has a date limit, which counts here as for a finished payment.</summary>
		[TestMethod]
		public void PartialPayment_OlderThanTheDateLimit_IsNotChangedWithInsPayEdit() {
			(ClaimPayment claimPayment,long claimNum)=NewPartialPayment(DateTime.Today.AddDays(-15));
			long userGroupNum=UserGroups.Insert(new UserGroup { Description=AccessRig.NewName("group ") });
			GroupPermissions.Insert(new GroupPermission { UserGroupNum=userGroupNum,PermType=EnumPermType.ClaimView });
			GroupPermissions.Insert(new GroupPermission { UserGroupNum=userGroupNum,PermType=EnumPermType.InsPayEdit,NewerDays=5 });
			UserGroups.RefreshCache();
			GroupPermissions.RefreshCache();
			Security.CurUser=AccessRig.NewUser("Synthetic-9",null,userGroupNum);
			WithBatch(claimPayment,formClaimPayBatch => Assert.IsFalse(AccessRig.Get<Control>(formClaimPayBatch,"butDelete").Enabled));
		}

		///<summary>A double click on an outstanding claim opens it; OK attaches it only for who may change the payment.</summary>
		[TestMethod]
		public void PartialPayment_AnOutstandingClaimThatIsOpened_IsNotAttachedByWhoOnlyLooks() {
			string OpenAndCountAttached(params EnumPermType[] arrayPermTypes) {
				(ClaimPayment claimPayment,long claimNumAttached)=NewPartialPayment(DateTime.Today);
				DataCore.NonQ("UPDATE claimproc SET ClaimPaymentNum=0 WHERE ClaimNum="+POut.Long(claimNumAttached));//outstanding now
				LogInWith(arrayPermTypes);
				int countWindows=0;
				WithBatch(claimPayment,formClaimPayBatch => {
					GridOD gridOut=AccessRig.Get<GridOD>(formClaimPayBatch,"gridOut");
					gridOut.BeginUpdate();
					gridOut.ListGridRows.Clear();
					gridOut.ListGridRows.Add(new GridRow { Tag=new ClaimPaySplit { ClaimNum=claimNumAttached } });
					gridOut.EndUpdate();
					AccessRig.Call(formClaimPayBatch,"gridOut_CellDoubleClick",gridOut,new ODGridClickEventArgs(0,0,MouseButtons.Left));
				},form => {
					countWindows++;
					Assert.IsInstanceOfType(form,typeof(FormClaimEdit));
					form.DialogResult=DialogResult.OK;
				});
				Assert.AreEqual(1,countWindows);
				return Count("claimproc WHERE ClaimPaymentNum="+POut.Long(claimPayment.ClaimPaymentNum));
			}
			Assert.AreEqual("0",OpenAndCountAttached(EnumPermType.ClaimView));
			Assert.AreEqual("1",OpenAndCountAttached(EnumPermType.ClaimView,EnumPermType.InsPayCreate));
		}
		#endregion

		#region The order of a finished payment's claims
		private static ClaimPayment NewFinishedPayment(DateTime dateCheck) {
			(ClaimPayment claimPayment,long claimNum)=NewPartialPayment(dateCheck);
			DataCore.NonQ("UPDATE claimpayment SET IsPartial=0 WHERE ClaimPaymentNum="+POut.Long(claimPayment.ClaimPaymentNum));
			return claimPayment;
		}

		///<summary>Opens the finished payment and presses Refresh; the claim's row has its number on the screen either way. Returns the number that is stored.</summary>
		private static string LookAtFinished(ClaimPayment claimPayment,bool isNew=false) {
			AccessRig.Run(() => {
				using FormClaimPayBatch formClaimPayBatch=new FormClaimPayBatch(ClaimPayments.GetOne(claimPayment.ClaimPaymentNum));
				formClaimPayBatch.IsFromClaim=true;
				formClaimPayBatch.IsNew=isNew;
				AccessRig.Call(formClaimPayBatch,"FormClaimPayEdit_Load");
				AccessRig.Call(formClaimPayBatch,"butRefresh_Click",null,EventArgs.Empty);
				Assert.AreEqual("1",AccessRig.Get<GridOD>(formClaimPayBatch,"gridAttached").ListGridRows.Single().Cells[0].Text);
			},OK_AND_YES);
			return GetPaymentRow(claimPayment);
		}

		[TestMethod]
		public void FinishedPayment_ItsClaimsOrder_IsWrittenOnlyWithInsPayEdit() {
			ClaimPayment claimPayment=NewFinishedPayment(DateTime.Today.AddDays(-15));
			LogInWith(EnumPermType.ClaimView);
			Assert.AreEqual("0",LookAtFinished(claimPayment));
			LogInWith(EnumPermType.ClaimView,EnumPermType.InsPayCreate);
			Assert.AreEqual("0",LookAtFinished(claimPayment),"to create is for an unfinished one");
			LogInWithInsPayEditOfTheLastDays(5);
			Assert.AreEqual("0",LookAtFinished(claimPayment),"older than the date limit");
			LogInWithInsPayEditOfTheLastDays(30);
			Assert.AreEqual("1",LookAtFinished(claimPayment));
			LogInWith(EnumPermType.InsPayCreate);
			Assert.AreEqual("1",LookAtFinished(NewFinishedPayment(DateTime.Today),isNew:true),"a new one, by who makes it");
		}

		[TestMethod]
		public void FinishedPayment_ItsClaimsOrder_IsSentToTheApiOnlyWithInsPayEdit() {
			ClaimPayment claimPayment=NewFinishedPayment(DateTime.Today);
			int countSent=0;
			Api.ApiClaims.FuncGetSessionOverride=() => {
				countSent++;
				throw new Api.ApiException("setClaimPaymentRowOrder",403,"not_granted","req-1","Synthetic refusal");
			};
			Func<Api.ApiArea,bool>? funcIsRoutedBefore=Api.ApiRouting.FuncIsRoutedOverride;
			Api.ApiRouting.FuncIsRoutedOverride=x => x==Api.ApiArea.Claims;
			try {
				LogInWith(EnumPermType.ClaimView,EnumPermType.InsPayCreate);
				LookAtFinished(claimPayment);
				Assert.AreEqual(0,countSent);
				LogInWith(EnumPermType.InsPayEdit);
				LookAtFinished(claimPayment);
				Assert.AreNotEqual(0,countSent);
			}
			finally {
				Api.ApiRouting.FuncIsRoutedOverride=funcIsRoutedBefore;
				Api.ApiClaims.FuncGetSessionOverride=null;
			}
		}
		#endregion The order of a finished payment's claims

		#region What closing the window writes
		///<summary>Opens the payment as WithBatch does and closes it: what the Audit Trail then says of insurance payments.</summary>
		private static string CloseAfter(ClaimPayment claimPayment,Action<FormClaimPayBatch> action,Action<Form>? actionWindow=null) {
			long securityLogNumBefore=AccessRig.MaxNum("securitylog","SecurityLogNum");
			WithBatch(claimPayment,formClaimPayBatch => {
				action(formClaimPayBatch);
				AccessRig.Call(formClaimPayBatch,"FormClaimPayBatch_FormClosing",null,new FormClosingEventArgs(CloseReason.UserClosing,false));
			},actionWindow);
			return string.Join(" | ",AccessRig.LogTexts(securityLogNumBefore,EnumPermType.InsPayCreate).Select(x => "created: "+x)
				.Concat(AccessRig.LogTexts(securityLogNumBefore,EnumPermType.InsPayEdit).Select(x => "edited: "+x)));
		}

		private static string LineOf(ClaimPayment claimPayment) {
			return "Insurance payment #"+claimPayment.ClaimPaymentNum;
		}

		///<summary>It said "Insurance Payment Edit" at every close, also of who only looked, and of who may not edit one.</summary>
		[TestMethod]
		public void ClosingAPayment_SaysThatItWasEdited_OnlyWhenItWas() {
			(ClaimPayment claimPayment,long claimNum)=NewPartialPayment(DateTime.Today);
			LogInWith(EnumPermType.ClaimView);
			Assert.AreEqual("",CloseAfter(claimPayment,x => { }),"who may only look");
			LogInWith(EnumPermType.ClaimView,EnumPermType.InsPayEdit);
			Assert.AreEqual("",CloseAfter(claimPayment,x => { }),"looked at, and it stays unfinished");
			Assert.AreEqual("edited: "+LineOf(claimPayment),CloseAfter(claimPayment,x => {
				AccessRig.Get<GridOD>(x,"gridAttached").SetSelected(0,true);
				AccessRig.Call(x,"butDetach_Click",null,EventArgs.Empty);
			}));
			Assert.AreEqual("0",Count("claimproc WHERE ClaimPaymentNum="+POut.Long(claimPayment.ClaimPaymentNum)));
		}

		[TestMethod]
		public void ClosingAPayment_ThatIsFinishedByIt_OrNew_SaysSo() {
			(ClaimPayment claimPayment,long claimNum)=NewPartialPayment(DateTime.Today);
			DataCore.NonQ("UPDATE claimpayment SET CheckAmt=(SELECT SUM(InsPayAmt) FROM claimproc WHERE ClaimPaymentNum="+POut.Long(claimPayment.ClaimPaymentNum)+") WHERE ClaimPaymentNum="
				+POut.Long(claimPayment.ClaimPaymentNum));
			LogInWith(EnumPermType.ClaimView,EnumPermType.InsPayEdit);
			Assert.AreEqual("edited: "+LineOf(claimPayment),CloseAfter(claimPayment,x => { }),"it comes to its amount: finished");
			Assert.IsFalse(ClaimPayments.GetOne(claimPayment.ClaimPaymentNum).IsPartial);
			Assert.AreEqual("",CloseAfter(claimPayment,x => { }),"finished, and looked at once more");
			Assert.AreEqual("created: "+LineOf(claimPayment),CloseAfter(claimPayment,x => {
				x.IsNew=true;
				x.DialogResult=DialogResult.OK;
			}));
		}

		///<summary>An EOB that is scanned into a payment has no other line.</summary>
		[TestMethod]
		public void ClosingAPayment_AfterAnEobWasAdded_SaysThatItWasEdited() {
			(ClaimPayment claimPayment,long claimNum)=NewPartialPayment(DateTime.Today);
			LogInWith(EnumPermType.ClaimView,EnumPermType.InsPayEdit);
			void View(FormClaimPayBatch formClaimPayBatch) => AccessRig.Call(formClaimPayBatch,"butView_Click",null,EventArgs.Empty);
			Assert.AreEqual("",CloseAfter(claimPayment,View),"only looked at");
			Assert.AreEqual("edited: "+LineOf(claimPayment),CloseAfter(claimPayment,View,form => {
				Assert.IsInstanceOfType(form,typeof(FormImages));
				EobAttaches.Insert(new EobAttach { ClaimPaymentNum=claimPayment.ClaimPaymentNum,FileName="Example.jpg",DateTCreated=DateTime.Now });
			}));
		}
		#endregion What closing the window writes

		#region Delete EOB in the report Unfinalized Insurance Payments
		///<summary>Delete EOB on the row of a payment as the report has it. actionMeanwhile: somebody else, after the list was filled.</summary>
		private static (bool isDeleted,string lines,List<string> listMessages) DeleteEob(ClaimPayment claimPayment,Action? actionMeanwhile=null) {
			string whereLines="securitylog WHERE PermType="+POut.Int((int)EnumPermType.InsPayEdit);
			int countLines=PIn.Int(Count(whereLines));
			ClaimPayment claimPaymentInRow=ClaimPayments.GetOne(claimPayment.ClaimPaymentNum);
			List<string> listMessages=AccessRig.Run(() => {
				using FormRpUnfinalizedInsPay formRpUnfinalizedInsPay=new FormRpUnfinalizedInsPay();
				GridOD gridMain=AccessRig.Get<GridOD>(formRpUnfinalizedInsPay,"gridMain");
				gridMain.BeginUpdate();
				gridMain.Columns.Add(new GridColumn("Type",120));
				gridMain.ListGridRows.Add(new GridRow("Partial Payment") { Tag=new RpUnfinalizedInsPay.UnfinalizedInsPay(nameof(RpUnfinalizedInsPay.UnfinalizedInsPay.UnfinalizedPaymentType.PartialPayment),
					null,0,"Example Dental Plan",claimPayment.CheckDate,DateTime.MinValue,100,claimPaymentInRow,null,1) });
				gridMain.EndUpdate();
				gridMain.SetSelected(0,true);
				actionMeanwhile?.Invoke();
				AccessRig.Call(formRpUnfinalizedInsPay,"deleteEOBToolStripMenuItem_Click",null,EventArgs.Empty);
			},OK_AND_YES);
			bool isDeleted=Count("claimpayment WHERE ClaimPaymentNum="+POut.Long(claimPayment.ClaimPaymentNum))=="0";
			Assert.AreEqual(isDeleted,Count("claimproc WHERE ClaimPaymentNum="+POut.Long(claimPayment.ClaimPaymentNum))=="0","its claims go or stay with it");
			return (isDeleted,(PIn.Int(Count(whereLines))-countLines).ToString(),listMessages);
		}

		private static void LogInWithInsPayEditOfTheLastDays(int days) {
			long userGroupNum=UserGroups.Insert(new UserGroup { Description=AccessRig.NewName("group ") });
			GroupPermissions.Insert(new GroupPermission { UserGroupNum=userGroupNum,PermType=EnumPermType.InsPayEdit,NewerDays=days });
			UserGroups.RefreshCache();
			GroupPermissions.RefreshCache();
			Security.CurUser=AccessRig.NewUser("Synthetic-9",null,userGroupNum);
		}

		[TestMethod]
		public void DeleteEob_OfAPartialPayment_AsksInsPayCreateOrInsPayEdit() {
			(ClaimPayment claimPayment,long claimNum)=NewPartialPayment(DateTime.Today);
			LogInWith(EnumPermType.Reports,EnumPermType.ClaimView);
			(bool isDeleted,string lines,List<string> listMessages)=DeleteEob(claimPayment);
			Assert.IsFalse(isDeleted);
			Assert.AreEqual("0",lines);
			AssertAsksFor(EnumPermType.InsPayEdit,listMessages);
			Assert.IsFalse(listMessages.Any(x => x.Contains("Delete this insurance check?")),"nothing is asked of who may not");
			foreach(EnumPermType permType in new[] { EnumPermType.InsPayCreate,EnumPermType.InsPayEdit }) {
				(claimPayment,claimNum)=NewPartialPayment(DateTime.Today);
				LogInWith(permType);
				(isDeleted,lines,listMessages)=DeleteEob(claimPayment);
				Assert.IsTrue(isDeleted,permType+": "+string.Join(" | ",listMessages));
				Assert.AreEqual("1",lines);
				Assert.IsFalse(listMessages.Any(x => x.Contains("Not authorized")),string.Join(" | ",listMessages));
			}
		}

		[TestMethod]
		public void DeleteEob_OlderThanTheDateLimit_IsRefusedWithInsPayEdit() {
			(ClaimPayment claimPayment,long claimNum)=NewPartialPayment(DateTime.Today.AddDays(-15));
			LogInWithInsPayEditOfTheLastDays(5);
			(bool isDeleted,string lines,List<string> listMessages)=DeleteEob(claimPayment);
			Assert.IsFalse(isDeleted,string.Join(" | ",listMessages));
			Assert.AreEqual("0",lines);
			LogInWithInsPayEditOfTheLastDays(30);
			Assert.IsTrue(DeleteEob(claimPayment).isDeleted);
		}

		///<summary>The lock date counts for Insurance Payment Edit, as for a finished payment.</summary>
		[TestMethod]
		public void DeleteEob_BeforeTheLockDate_IsRefusedWithInsPayEdit() {
			(ClaimPayment claimPayment,long claimNum)=NewPartialPayment(DateTime.Today.AddDays(-15));
			LogInWith(EnumPermType.InsPayEdit);
			using(PrefsFor prefsFor=new PrefsFor((PrefName.SecurityLockDate,POut.Date(DateTime.Today.AddDays(-10),false)))) {
				Assert.IsFalse(DeleteEob(claimPayment).isDeleted);
			}
			Assert.IsTrue(DeleteEob(claimPayment).isDeleted);
		}

		///<summary>A payment that somebody finished while the report was open is a finished one: Insurance Payment Create is not enough. One that is gone is not deleted twice, with a line.</summary>
		[TestMethod]
		public void DeleteEob_GoesByThePaymentAsItIsNow() {
			(ClaimPayment claimPayment,long claimNum)=NewPartialPayment(DateTime.Today);
			LogInWith(EnumPermType.InsPayCreate);
			(bool isDeleted,string lines,List<string> listMessages)=DeleteEob(claimPayment,() => DataCore.NonQ("UPDATE claimpayment SET IsPartial=0 WHERE ClaimPaymentNum="+POut.Long(claimPayment.ClaimPaymentNum)));
			Assert.IsFalse(isDeleted);
			Assert.AreEqual("0",lines);
			AssertAsksFor(EnumPermType.InsPayEdit,listMessages);
			(claimPayment,claimNum)=NewPartialPayment(DateTime.Today);
			(isDeleted,lines,listMessages)=DeleteEob(claimPayment,() => ClaimPayments.Delete(claimPayment));
			Assert.AreEqual("0",lines);
			Assert.IsTrue(listMessages.Any(x => x.Contains("This claim payment has been deleted.")),string.Join(" | ",listMessages));
		}

		///<summary>With the claims' area at the OpenPMS API: who may not is told before anything is sent, and what the API refuses is not deleted by the program, nor logged.</summary>
		[TestMethod]
		public void DeleteEob_ThroughTheApi_IsAskedForOnlyByWhoMay() {
			(ClaimPayment claimPayment,long claimNum)=NewPartialPayment(DateTime.Today);
			int countSent=0;
			Api.ApiClaims.FuncGetSessionOverride=() => {
				countSent++;
				throw new Api.ApiException("getClaimPayment",403,"not_granted","req-1","Synthetic refusal");
			};
			Func<Api.ApiArea,bool>? funcIsRoutedBefore=Api.ApiRouting.FuncIsRoutedOverride;
			Api.ApiRouting.FuncIsRoutedOverride=x => x==Api.ApiArea.Claims;
			try {
				LogInWith(EnumPermType.Reports,EnumPermType.ClaimView);
				(bool isDeleted,string lines,List<string> listMessages)=DeleteEob(claimPayment);
				Assert.IsFalse(isDeleted);
				Assert.AreEqual(0,countSent);
				AssertAsksFor(EnumPermType.InsPayEdit,listMessages);
				LogInWith(EnumPermType.InsPayCreate);
				(isDeleted,lines,listMessages)=DeleteEob(claimPayment);
				Assert.IsFalse(isDeleted);
				Assert.AreEqual(1,countSent);
				Assert.AreEqual("0",lines);
				Assert.IsTrue(listMessages.Any(x => x.Contains("Synthetic refusal")),string.Join(" | ",listMessages));
			}
			finally {
				Api.ApiRouting.FuncIsRoutedOverride=funcIsRoutedBefore;
				Api.ApiClaims.FuncGetSessionOverride=null;
			}
		}
		#endregion Delete EOB in the report Unfinalized Insurance Payments
	}
}
