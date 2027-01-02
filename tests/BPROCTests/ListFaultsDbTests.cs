// Lists and windows that did more than they were asked to: a note written over the notes of other lines, every line taken where only some were marked, screenings deleted or changed by looking at them. Each test fails
// without its cure. The windows are driven (WindowRig) on this run's scratch database. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using UnitTestsCore;

namespace BPROCTests {
	[TestClass]
	public class ListFaultsDbTests {
		[TestInitialize]
		public void TestInitialize() {
			ProcDb.Begin();
		}

		///<summary>Rows that stand for what the list has read, without their texts.</summary>
		private static GridOD FillRows(object window,string nameGrid,IEnumerable<object> enumerableTags) {
			GridOD gridOD=WindowRig.Get<GridOD>(window,nameGrid);
			gridOD.BeginUpdate();
			if(gridOD.Columns.Count==0) {
				gridOD.Columns.Add(new GridColumn("",100));
			}
			gridOD.ListGridRows.Clear();
			foreach(object tag in enumerableTags) {
				GridRow gridRow=new GridRow { Tag=tag };
				for(int i=0;i<gridOD.Columns.Count;i++) {
					gridRow.Cells.Add("");
				}
				gridOD.ListGridRows.Add(gridRow);
			}
			gridOD.EndUpdate();
			return gridOD;
		}

		///<summary>Assign User wrote the note box over the note of each selected line, also when nothing was typed. Now an empty box leaves the notes alone, and before another note is replaced somebody is asked.</summary>
		[TestMethod]
		[DataRow("",null,"Called them.|")]
		[DataRow("Fax sent.",DialogResult.Yes,"Fax sent.|Fax sent.")]
		[DataRow("Fax sent.",DialogResult.No,"Called them.|")]
		[DataRow("Fax sent.",DialogResult.Cancel,"Called them.|")]
		public void InsVerify_AssignUser_LeavesTheNotes(string typed,DialogResult? answer,string notes) {
			long userNum=Security.CurUser.UserNum;
			List<InsVerify> listInsVerifies=new List<InsVerify>();
			foreach((VerifyTypes verifyTypes,string note) in new[] { (VerifyTypes.PatientEnrollment,"Called them."),(VerifyTypes.InsuranceBenefit,"") }) {
				InsVerify insVerify=new InsVerify { VerifyType=verifyTypes,FKey=990000+DateTime.Now.Ticks%9000,Note=note };
				insVerify.InsVerifyNum=OpenPmsDentalBusiness.Crud.InsVerifyCrud.Insert(insVerify);
				listInsVerifies.Add(insVerify);
			}
			List<string> listMessages=WindowRig.Run(() => {
				using FormInsVerificationList formInsVerificationList=new FormInsVerificationList();
				WindowRig.Call(formInsVerificationList,"FormInsVerificationList_Load");
				OpenPmsDental.UI.TabControl tabControl=WindowRig.Get<OpenPmsDental.UI.TabControl>(formInsVerificationList,"tabControl1");
				tabControl.SelectedTab=WindowRig.Get<OpenPmsDental.UI.TabPage>(formInsVerificationList,"tabAssignStandard");
				GridOD gridOD=FillRows(formInsVerificationList,"gridAssignStandard",listInsVerifies.Select(x => x.VerifyType==VerifyTypes.PatientEnrollment ? new InsVerifyGridObject { InsVerifyPat=x }
					: new InsVerifyGridObject { InsVerifyPlan=x }));
				gridOD.SetAll(true);
				WindowRig.Set(formInsVerificationList,"_userNumAssign",userNum);
				WindowRig.Get<Control>(formInsVerificationList,"textInsVerifyNoteStandard").Text=typed;
				WindowRig.Call(formInsVerificationList,"butAssignUser_Click");
			},form => {
				if(answer==null) {
					return false;
				}
				WindowRig.CallThis(form,"Answer",answer.Value);
				return true;
			});
			Assert.AreEqual(answer==null ? 0 : 1,listMessages.Count,string.Join(" | ",listMessages));
			List<InsVerify> listStored=listInsVerifies.ConvertAll(x => OpenPmsDentalBusiness.Crud.InsVerifyCrud.SelectOne(x.InsVerifyNum));
			Assert.AreEqual(notes,string.Join("|",listStored.Select(x => x.Note)));
			Assert.AreEqual(answer==DialogResult.Cancel ? 0 : 2,listStored.Count(x => x.UserNum==userNum));
		}

		///<summary>Opening a screening group deleted each screening whose sheet is another patient's: a message said so, nobody was asked, and the findings were gone. Now its line says it.</summary>
		[TestMethod]
		public void AScreeningGroup_OpenedWithASheetOfAnotherPatient_DeletesNothing_AndMarksTheLine() {
			Patient patient=PatientT.CreatePatient(lName:"Sampleton",fName:"Anna");
			Patient patientOther=PatientT.CreatePatient(lName:"Sampleton",fName:"Blake");
			ScreenGroup screenGroup=new ScreenGroup { Description="School",SGDate=DateTime.Today,ProvName="" };
			screenGroup.ScreenGroupNum=ScreenGroups.Insert(screenGroup);
			ScreenPat screenPat=new ScreenPat { PatNum=patient.PatNum,ScreenGroupNum=screenGroup.ScreenGroupNum };
			screenPat.ScreenPatNum=ScreenPats.Insert(screenPat);
			Sheet sheet=new Sheet { SheetType=SheetTypeEnum.Screening,PatNum=patientOther.PatNum,DateTimeSheet=DateTime.Now,Description="Screening",FontName="Arial",FontSize=9,Width=850,Height=1100 };
			sheet.SheetNum=OpenPmsDentalBusiness.Crud.SheetCrud.Insert(sheet);
			Screens.Insert(new OpenPmsDentalBusiness.Screen { ScreenGroupNum=screenGroup.ScreenGroupNum,ScreenGroupOrder=1,ScreenPatNum=screenPat.ScreenPatNum,SheetNum=sheet.SheetNum,HasCaries=YN.Yes,
				Comments="Lower left" });
			string shown="";
			List<string> listMessages=WindowRig.Run(() => {
				using FormScreenGroupEdit formScreenGroupEdit=new FormScreenGroupEdit(ScreenGroups.GetScreenGroup(screenGroup.ScreenGroupNum));
				WindowRig.Call(formScreenGroupEdit,"FormScreenGroup_Load");
				shown=string.Join("|",WindowRig.Get<GridOD>(formScreenGroupEdit,"gridMain").ListGridRows.Select(x => x.Cells.Last().Text));
			});
			Assert.AreEqual("Lower left",Screens.GetScreensForGroup(screenGroup.ScreenGroupNum).Single().Comments,string.Join(" | ",listMessages));
			StringAssert.StartsWith(shown,"The screening's sheet is another patient's: Sampleton, Blake");
			StringAssert.EndsWith(shown,"Lower left");
		}

		///<summary>After a patient of the group was edited, sex, grade and birth date of the chart replaced what somebody had corrected in the screening. Only what was changed in the chart goes along now, and not over such a
		///correction.</summary>
		[TestMethod]
		public void AScreening_WhatSomebodyCorrectedInIt_StaysWhenThePatientIsEdited() {
			Patient patient=PatientT.CreatePatient(lName:"Sampleton",fName:"Casey",birthDate:new DateTime(2017,3,4));
			DataCore.NonQ("UPDATE patient SET Gender="+(int)PatientGender.Male+",GradeLevel="+(int)PatientGrade.Third+" WHERE PatNum="+patient.PatNum);
			ScreenGroup screenGroup=new ScreenGroup { Description="School",SGDate=DateTime.Today,ProvName="" };
			screenGroup.ScreenGroupNum=ScreenGroups.Insert(screenGroup);
			ScreenPat screenPat=new ScreenPat { PatNum=patient.PatNum,ScreenGroupNum=screenGroup.ScreenGroupNum };
			screenPat.ScreenPatNum=ScreenPats.Insert(screenPat);
			Screens.Insert(new OpenPmsDentalBusiness.Screen { ScreenGroupNum=screenGroup.ScreenGroupNum,ScreenGroupOrder=1,ScreenPatNum=screenPat.ScreenPatNum,Birthdate=new DateTime(2016,3,4),
				Gender=PatientGender.Female,GradeLevel=PatientGrade.Third,Comments="" });
			void Edit(PatientGrade patientGrade) {
				List<string> listMessages=WindowRig.Run(() => {
					using FormScreenGroupEdit formScreenGroupEdit=new FormScreenGroupEdit(ScreenGroups.GetScreenGroup(screenGroup.ScreenGroupNum));
					WindowRig.Call(formScreenGroupEdit,"FormScreenGroup_Load");
					WindowRig.Get<GridOD>(formScreenGroupEdit,"gridScreenPats").SetSelected(0,true);
					WindowRig.CallThis(formScreenGroupEdit,"gridScreenPats_CellDoubleClick",formScreenGroupEdit,new ODGridClickEventArgs(0,0,MouseButtons.Left));
				},form => {
					if(!(form is FormPatientEdit formPatientEdit)) {
						return false;
					}
					formPatientEdit.Patient.GradeLevel=patientGrade;//as the window leaves it after Save
					formPatientEdit.DialogResult=DialogResult.OK;
					return true;
				});
				Assert.AreEqual(1,listMessages.Count,string.Join(" | ",listMessages));
			}
			Edit(PatientGrade.Third);
			OpenPmsDentalBusiness.Screen screen=Screens.GetScreensForGroup(screenGroup.ScreenGroupNum).Single();
			Assert.AreEqual((new DateTime(2016,3,4),PatientGender.Female,PatientGrade.Third),(screen.Birthdate.Date,screen.Gender,screen.GradeLevel),"Nothing was changed in the chart.");
			Edit(PatientGrade.Fourth);
			screen=Screens.GetScreensForGroup(screenGroup.ScreenGroupNum).Single();
			Assert.AreEqual((new DateTime(2016,3,4),PatientGender.Female,PatientGrade.Fourth),(screen.Birthdate.Date,screen.Gender,screen.GradeLevel),"The new grade goes along.");
		}

		///<summary>Outstanding Insurance Claims: Update Custom Tracking changed every claim of the list, whatever was selected, and Zero Claims took all of them when none was.</summary>
		[TestMethod]
		public void OutstandingClaims_TrackingAndZero_TakeTheSelectedOnesAlone() {
			InsPlan insPlan=InsPlanT.CreateInsPlan(CarrierT.CreateCarrier("Example Mutual").CarrierNum);
			List<Claim> listClaims=new List<Claim>();
			foreach(string fName in new[] { "Alex","Blake","Casey" }) {
				Patient patient=PatientT.CreatePatient(lName:"Sampleton",fName:fName);
				Claim claim=new Claim { PatNum=patient.PatNum,PlanNum=insPlan.PlanNum,InsSubNum=InsSubT.CreateInsSub(patient.PatNum,insPlan.PlanNum,"ID"+fName).InsSubNum,ClaimStatus="S",ClaimType="P",
					DateSent=DateTime.Today.AddDays(-60),DateService=DateTime.Today.AddDays(-65),ClaimFee=100 };
				Claims.Insert(claim);
				listClaims.Add(claim);
			}
			List<long> listUpdated=new List<long>();
			List<string> Press(string method,params int[] arraySelected) {
				listUpdated.Clear();
				return WindowRig.Run(() => {
					using FormRpOutstandingIns formRpOutstandingIns=new FormRpOutstandingIns();
					GridOD gridOD=FillRows(formRpOutstandingIns,"gridMain",listClaims.Select(x => new RpOutstandingIns.OutstandingInsClaim { ClaimNum=x.ClaimNum,PatNum=x.PatNum }));
					arraySelected.ToList().ForEach(x => gridOD.SetSelected(x,true));
					WindowRig.Call(formRpOutstandingIns,method);
				},form => {
					if(form is FormClaimCustomTrackingUpdate) {
						listUpdated.AddRange(WindowRig.Get<List<Claim>>(form,"_listClaims").Select(x => x.ClaimNum));
					}
					return false;//closed without saving
				});
			}
			Press("buttonUpdateCustomTrack_Click",1);
			CollectionAssert.AreEqual(new[] { listClaims[1].ClaimNum },listUpdated);
			foreach(string method in new[] { "buttonUpdateCustomTrack_Click","butZeroClaims_Click" }) {
				StringAssert.Contains(Press(method).Single(),"Please select the claims first.",method);
				Assert.AreEqual(0,listUpdated.Count);
			}
			StringAssert.Contains(Press("butZeroClaims_Click",2).Single(),"clears out the selected claims","It asks, and No leaves them.");
		}

		///<summary>Edit Procedure, Change: scaling of the lower left stays there with another code. It went to the upper right.</summary>
		[TestMethod]
		public void AnotherCode_KeepsTheQuadrantTheSextantAndTheArch() {
			foreach((TreatmentArea treatmentArea,string surf,string expected) in new[] { (TreatmentArea.Quad,"LL","LL"),(TreatmentArea.Quad,"","UR"),(TreatmentArea.Sextant,"5","5"),(TreatmentArea.Sextant,"UR","1"),
				(TreatmentArea.Arch,"L","L"),(TreatmentArea.Arch,"","U"),(TreatmentArea.Surf,"MOD","MOD") })
			{
				Assert.AreEqual(expected,FormProcEdit.GetAreaForNewCode(treatmentArea,surf),treatmentArea+" "+surf);
			}
		}

		[TestMethod]
		public void LaserLabels_WhatIsEmpty_LeavesNoCommaAndNoBlankLine() {
			Assert.AreEqual("Ann B Example\r\n1 Main Street\r\nUnit 2\r\nNewtown, CA   90001",FormRpLaserLabels.GetLabelText("Ann B Example","1 Main Street","Unit 2","Newtown","CA","90001"));
			Assert.AreEqual("Ann Example\r\n1 Main Street\r\nNewtown, CA   90001",FormRpLaserLabels.GetLabelText("Ann  Example","1 Main Street","","Newtown","CA","90001"));
			Assert.AreEqual("Ann Example\r\nCA   90001",FormRpLaserLabels.GetLabelText("Ann  Example","",""," ","CA","90001"));
			Assert.AreEqual("Ann Example\r\nNewtown",FormRpLaserLabels.GetLabelText("Ann  Example","","","Newtown","",""));
			Assert.AreEqual("",FormRpLaserLabels.GetLabelText("   "," "," "," "," "," "),"A label left free at the start of the sheet: it had a comma.");
		}

		///<summary>Reports > Standard, Find: the words in any order, of the report's name or its group's.</summary>
		[TestMethod]
		public void AReportIsFoundByWords() {
			foreach((string search,bool isFound) in new[] { ("",true),("aging",true),("AGING a/r",true),("monthly aging",true),("agi",true),("aging daily",false),("x",false) }) {
				Assert.AreEqual(isFound,ReportSearch.IsMatch(search,"Aging of A/R","Monthly"),search);
			}
			WindowRig.Run(() => {
				using FormReportsMore formReportsMore=new FormReportsMore();
				Assert.AreNotEqual(IntPtr.Zero,formReportsMore.Handle);
				WindowRig.Call(formReportsMore,"FormReportsMore_Load");
				string[] arrayLists=new[] { "listProdInc","listDaily","listMonthly","listLists","listPublicHealth" };
				List<string> GetShown() => arrayLists.SelectMany(x => WindowRig.Get<OpenPmsDental.UI.ListBox>(formReportsMore,x).Items.GetAll<object>().Select(y => y.ToString()!)).ToList();
				List<int> GetHeights() => arrayLists.Select(x => WindowRig.Get<OpenPmsDental.UI.ListBox>(formReportsMore,x).Height).ToList();
				List<string> listAll=GetShown();
				List<int> listHeights=GetHeights();
				System.Windows.Forms.TextBox textFind=WindowRig.Get<System.Windows.Forms.TextBox>(formReportsMore,"textFind");
				textFind.Text="supply usage";
				CollectionAssert.AreEqual(new[] { ForkStandardReports.SupplyUsage },GetShown());
				textFind.Text="";
				CollectionAssert.AreEqual(listAll,GetShown());
				CollectionAssert.AreEqual(listHeights,GetHeights(),"As high as before.");
			});
		}

		///<summary>Edit Patient, Same for entire family: whoever has something of their own is named before it is replaced. Not whoever shares the old one: they go along.</summary>
		[TestMethod]
		public void SameForFamily_NamesWhoHasSomethingElse() {
			Patient NewMember(long patNum,string fName,string address,string wirelessPhone,PatientStatus patStatus=PatientStatus.Patient) => new Patient { PatNum=patNum,FName=fName,LName="Example",Address=address,City="Newtown",
				State="CA",Zip="90001",WirelessPhone=wirelessPhone,PatStatus=patStatus };
			Patient patientOld=NewMember(1,"Ann","1 Old Road","(555) 555-0101");
			Patient patient=NewMember(1,"Ann","2 New Road","(555) 555-0102");
			Patient[] arrayFamily=new[] { patientOld,NewMember(2,"Ben","1 OLD ROAD ","(555) 555-0101"),NewMember(3,"Cleo","9 Far Road","(555) 555-0109"),NewMember(4,"Dan","2 New Road",""),
				NewMember(5,"Eve","8 Left Road","",PatientStatus.Archived) };
			string GetTexts(SameForFamily sameForFamily) => string.Join("|",sameForFamily.GetTexts(patient,patientOld,arrayFamily));
			Assert.AreEqual("Cleo Example: address 9 Far Road, Newtown, CA 90001",GetTexts(new SameForFamily { IsAddress=true }));
			Assert.AreEqual("Cleo Example: address 9 Far Road, Newtown, CA 90001; mobile phone (555) 555-0109|Eve Example: address 8 Left Road, Newtown, CA 90001",
				GetTexts(new SameForFamily { IsAddress=true,IsPhones=true,IsArchivedToo=true }));
			Assert.AreEqual("",GetTexts(new SameForFamily { IsNotes=true,IsArriveEarly=true,IsBilling=true }));
			Assert.AreEqual("",GetTexts(new SameForFamily()));
		}

		///<summary>The merge windows of discount plans, billing types and allergies say what doesn't match, as those of insurance plans, providers and medications do.</summary>
		[TestMethod]
		public void Merges_SayWhatDoesNotMatch() {
			DiscountPlan discountPlanInto=new DiscountPlan { Description="Into",ExamFreqLimit=2,AnnualMax=1000,PlanNote="Cash" };
			DiscountPlan discountPlanFrom=discountPlanInto.Copy();
			discountPlanFrom.Description="From";
			Assert.AreEqual(0,MergeMismatches.GetForDiscountPlans(discountPlanInto,discountPlanFrom).Count,"Their names are on the screen.");
			discountPlanFrom.ExamFreqLimit=-1;
			discountPlanFrom.AnnualMax=1500;
			CollectionAssert.AreEqual(new[] { "Annual Max: "+1000.ToString("c")+" / "+1500.ToString("c"),"Exam Frequency Limit: 2 / none" },MergeMismatches.GetForDiscountPlans(discountPlanInto,discountPlanFrom));
			Assert.AreEqual("E=Email bill, C=Collection, CE=Collection Excluded: none / C",
				MergeMismatches.GetForBillingTypes(new Def { ItemName="Standard",ItemValue="" },new Def { ItemName="Collections",ItemValue="C" }).Single());
			CollectionAssert.AreEqual(new[] { "UNII Code: 2LQ0UUW8IN / none","Hidden: none / X" },
				MergeMismatches.GetForAllergies(new AllergyDef { Description="Latex",UniiCode="2LQ0UUW8IN" },new AllergyDef { Description="Latex gloves",IsHidden=true }));
			Assert.AreEqual("",MergeMismatches.GetText(new List<string>()));
			StringAssert.EndsWith(MergeMismatches.GetText(new List<string> { "A: 1 / 2" }),"A: 1 / 2\r\n\r\n");
		}

		///<summary>What a colleague typed for a member since the window opened is what would be lost; and the super family's box asks for everybody in it.</summary>
		[TestMethod]
		public void SameForFamily_GoesByWhatTheMembersHaveNow() {
			Patient patient=PatientT.CreatePatient("SameNow");
			Patient patientMember=PatientT.CreatePatient("SameNow2");
			Patient patientSuper=PatientT.CreatePatient("SameNow3");
			void Change(Patient patientChanged,Action<Patient> action) {
				Patient patientBefore=patientChanged.Copy();
				action(patientChanged);
				Patients.Update(patientChanged,patientBefore);
			}
			foreach(Patient patientSame in new[] { patient,patientMember,patientSuper }) {
				Change(patientSame,x => { x.Address="1 Example Street"; x.City="Newtown"; x.SuperFamily=patient.PatNum; });
			}
			Change(patientMember,x => x.Guarantor=patient.Guarantor);
			Patient patientOld=patient.Copy();
			patient.Address="2 Example Street";
			SameForFamily sameForFamily=new SameForFamily { IsAddress=true };
			Assert.AreEqual(0,sameForFamily.ReadTexts(patient,patientOld).Count);
			Change(patientMember,x => x.Address="9 Far Road");
			Change(patientSuper,x => x.Address="8 Left Road");
			StringAssert.Contains(sameForFamily.ReadTexts(patient,patientOld).Single(),"address 9 Far Road, Newtown");
			sameForFamily.IsAddressOfSuperFamily=true;
			Assert.AreEqual(2,sameForFamily.ReadTexts(patient,patientOld).Count);
			StringAssert.Contains(sameForFamily.ReadTexts(patient,patientOld)[1],"address 8 Left Road, Newtown");
			Assert.AreEqual(0,new SameForFamily().ReadTexts(patient,patientOld).Count);
		}
	}
}
