// The real Edit Insurance Plan window on a scratch database: built and loaded the way ShowDialog loads it (FormODBase lays it out, then the
// Load event fills it), but never shown. Checks what only the running code decides: which panels the visibility rules hide, the space the
// hidden Canadian fields leave to the benefits grid, the write-off wording and help text, where the employer and carrier drop-downs open, and
// the audit entries of a dropped plan (v26_1-tools-audit-insplan-drop). Synthetic rows only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.Collections.Generic;
using System.Data;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Windows.Forms;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api.InsuranceSetup;

namespace M2INSPLANTests {
	[TestClass]
	public class FormInsPlanWindowTests {
		///<summary>Control.STATE_VISIBLE. A control's own visible flag: Control.Visible also needs every parent shown, and this window never is.</summary>
		private const int STATE_VISIBLE=0x2;
		///<summary>Control.GetState: GetState(int) on the .NET Framework, GetState(States) on .NET, whose internal States enum has the same values
		///(S3b-5).</summary>
		private static readonly MethodInfo _methodGetState=typeof(Control).GetMethods(BindingFlags.Instance|BindingFlags.NonPublic)
			.Single(x => x.Name=="GetState" && x.GetParameters().Length==1
				&& (x.GetParameters()[0].ParameterType==typeof(int) || x.GetParameters()[0].ParameterType.IsEnum));
		private static int _countFixtures;
		///<summary>PrintWindow flag: render the whole window, child windows included, even where it is off screen.</summary>
		private const uint PW_RENDERFULLCONTENT=2;

		[System.Runtime.InteropServices.DllImport("user32.dll")]
		private static extern bool PrintWindow(IntPtr hwnd,IntPtr hdc,uint flags);

		[TestInitialize]
		public void TestInitialize() {
			InsPlanDb.Begin();
		}

		#region Helpers
		private class Fixture {
			public Patient Patient;
			public Carrier Carrier;
			public InsPlan InsPlan;
			public InsSub InsSub;
			public PatPlan PatPlan;
		}

		///<summary>A patient with one plan of a new carrier, as the subscriber.</summary>
		private static Fixture InsertFixture(string carrierName) {
			_countFixtures++;
			Fixture fixture=new Fixture();
			Patient patient=new Patient();
			patient.FName="Plan"+_countFixtures;
			patient.LName="Synthetic";
			patient.PatStatus=PatientStatus.Patient;
			patient.Birthdate=new DateTime(1980,1,1);
			patient.Address="";
			patient.City="";
			patient.State="";
			patient.Zip="";
			patient.WirelessPhone="";
			Patients.Insert(patient,false);
			Patient patientOld=patient.Copy();
			patient.Guarantor=patient.PatNum;
			Patients.Update(patient,patientOld);
			fixture.Patient=patient;
			Carrier carrier=new Carrier() { CarrierName=carrierName,Address="",Address2="",City="",State="",Zip="",Phone="",ElectID="",CDAnetVersion="",TIN="" };
			Carriers.Insert(carrier);
			Carriers.RefreshCache();
			fixture.Carrier=carrier;
			InsPlan insPlan=new InsPlan() { CarrierNum=carrier.CarrierNum,GroupName="Synthetic Group",GroupNum="SG"+_countFixtures,PlanNote="",PlanType="",
				TrojanID="",DivisionNo="",CanadianPlanFlag="",CanadianDiagnosticCode="",CanadianInstitutionCode="",RxBIN="",SopCode="",
				ExclusionFeeRule=ExclusionRule.UseUcrFee };
			InsPlans.Insert(insPlan);
			fixture.InsPlan=insPlan;
			InsSub insSub=new InsSub() { PlanNum=insPlan.PlanNum,Subscriber=patient.PatNum,SubscriberID="SUB"+_countFixtures,BenefitNotes="",SubscNote="",
				ReleaseInfo=true,AssignBen=true };
			InsSubs.Insert(insSub);
			fixture.InsSub=insSub;
			PatPlan patPlan=new PatPlan() { PatNum=patient.PatNum,InsSubNum=insSub.InsSubNum,PatID="",Relationship=Relat.Self,Ordinal=1 };
			PatPlans.Insert(patPlan);
			fixture.PatPlan=patPlan;
			return fixture;
		}

		///<summary>Runs the action on an STA thread with the given culture, as the window runs in the program. Rethrows what it throws.</summary>
		private static void RunSta(string cultureName,Action action) {
			Exception exception=null;
			Thread thread=new Thread(() => {
				try {
					Thread.CurrentThread.CurrentCulture=new CultureInfo(cultureName);
					action();
				}
				catch(Exception ex) {
					exception=ex;
				}
			});
			thread.SetApartmentState(ApartmentState.STA);
			thread.Start();
			thread.Join();
			if(exception is UnitTestAssertException) {
				throw exception;
			}
			if(exception!=null) {
				throw new Exception("The window failed: "+exception.GetBaseException().Message,exception);
			}
		}

		///<summary>Builds the window and loads it the way ShowDialog does: FormODBase.OnLoad lays the form out, then raises Load. Not shown.</summary>
		private static FormInsPlan OpenWindow(Fixture fixture) {
			FormInsPlan formInsPlan=new FormInsPlan(fixture.InsPlan,fixture.PatPlan,fixture.InsSub);
			typeof(Form).GetMethod("OnLoad",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(formInsPlan,new object[] { EventArgs.Empty });
			return formInsPlan;
		}

		private static T GetField<T>(FormInsPlan formInsPlan,string name) {
			FieldInfo fieldInfo=typeof(FormInsPlan).GetField(name,BindingFlags.Instance|BindingFlags.NonPublic);
			Assert.IsNotNull(fieldInfo,"No field "+name);
			return (T)fieldInfo.GetValue(formInsPlan);
		}

		private static Control GetControl(FormInsPlan formInsPlan,string name) {
			return GetField<Control>(formInsPlan,name);
		}

		private static bool IsSetVisible(Control control) {
			Type typeState=_methodGetState.GetParameters()[0].ParameterType;
			return (bool)_methodGetState.Invoke(control,new object[] { typeState.IsEnum ? Enum.ToObject(typeState,STATE_VISIBLE) : (object)STATE_VISIBLE });
		}

		///<summary>The control's containers up to the form (not included); fails when the chain does not reach it.</summary>
		private static List<Control> GetAncestors(FormInsPlan formInsPlan,Control control) {
			List<Control> listAncestors=new List<Control>();
			for(Control controlParent=control.Parent;controlParent!=formInsPlan;controlParent=controlParent.Parent) {
				Assert.IsNotNull(controlParent,control.Name+" is not on the window.");
				listAncestors.Add(controlParent);
			}
			return listAncestors;
		}

		private static DataTable GetSecurityLogs(EnumPermType enumPermType,long planNum) {
			return DataCore.GetTable("SELECT LogText FROM securitylog WHERE PermType="+POut.Int((int)enumPermType)+" AND FKey="+POut.Long(planNum));
		}
		#endregion Helpers

		[TestMethod]
		public void UsOffice_EveryOldControlIsOnTheWindow_OnlyCanadianAndOrthoHidden() {
			Prefs.UpdateBool(PrefName.OrthoEnabled,false);
			Fixture fixture=InsertFixture("Window Dental A");
			RunSta("en-US",() => {
				using FormInsPlan formInsPlan=OpenWindow(fixture);
				List<string> listProblems=new List<string>();
				foreach(string[] arrayOld in LayoutDesignerTests.GetOldControls().Where(x => x[2]=="keep" && x[0]!="toolTip1")) {
					Control control=GetControl(formInsPlan,arrayOld[0]);
					if(control==null) {
						listProblems.Add(arrayOld[0]+" is null");
						continue;
					}
					List<Control> listAncestors=GetAncestors(formInsPlan,control);
					if(listAncestors.Any(x => x is OpenPmsDental.UI.TabPage || x is OpenPmsDental.UI.TabControl || x is System.Windows.Forms.TabPage)) {
						listProblems.Add(arrayOld[0]+" is on a tab page");
					}
					if(listAncestors.OfType<ScrollableControl>().Any(x => x.AutoScroll)) {
						listProblems.Add(arrayOld[0]+" is in a scrolling panel");
					}
					//Only the panels the 24.3 rules hide in this office may hide a control: Canadian fields outside Canada, ortho when it is off, and
					//Import Benefits when Trojan and IAP are off (all its controls are hidden then; ground rule 7).
					foreach(Control controlHidden in listAncestors.Where(x => !IsSetVisible(x))) {
						if(controlHidden.Name!="groupCanadian" && controlHidden.Name!="groupOrtho" && controlHidden.Name!="groupBox1") {
							listProblems.Add(arrayOld[0]+" is hidden by "+controlHidden.Name);
						}
					}
				}
				Assert.AreEqual("",string.Join("; ",listProblems));
				Assert.IsFalse(IsSetVisible(GetControl(formInsPlan,"groupCanadian")));
				Assert.IsFalse(IsSetVisible(GetControl(formInsPlan,"groupOrtho")));
				Assert.IsFalse(IsSetVisible(GetControl(formInsPlan,"butPatOrtho")));
				Assert.IsFalse(IsSetVisible(GetControl(formInsPlan,"groupBox1")),"The empty Import Benefits group shows.");
				foreach(string name in new[] { "panelPat","groupSubscriber","panelPlan","panelOrthInfo","gridBenefits","butBenefits","textPlanNote",
					"groupRequestBen","butSave","butDrop","butPick","butAudit","butHistory" })
				{
					Assert.IsTrue(IsSetVisible(GetControl(formInsPlan,name)),name+" is hidden.");
				}
				//The plan's data is in the moved controls.
				Assert.AreEqual(fixture.InsPlan.PlanNum.ToString(),GetControl(formInsPlan,"textInsPlanNum").Text);
				Assert.AreEqual("Window Dental A",GetControl(formInsPlan,"textCarrier").Text);
				Assert.AreEqual(fixture.InsSub.SubscriberID,GetControl(formInsPlan,"textSubscriberID").Text);
			});
		}

		[TestMethod]
		public void PlanFromTheInsurancePlansList_OpensWithoutPatientAndSubscriber() {
			//Lists > Insurance Plans opens the window with no patient plan and no subscription: the 24.3 rules hide those panels.
			Fixture fixture=InsertFixture("Window Dental G");
			RunSta("en-US",() => {
				using FormInsPlan formInsPlan=new FormInsPlan(fixture.InsPlan,null,null);
				typeof(Form).GetMethod("OnLoad",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(formInsPlan,new object[] { EventArgs.Empty });
				Assert.IsFalse(IsSetVisible(GetControl(formInsPlan,"panelPat")));
				Assert.IsFalse(IsSetVisible(GetControl(formInsPlan,"groupSubscriber")));
				Assert.IsFalse(IsSetVisible(GetControl(formInsPlan,"butPick")));
				Assert.IsFalse(IsSetVisible(GetControl(formInsPlan,"butDelete")));
				Assert.IsTrue(IsSetVisible(GetControl(formInsPlan,"panelPlan")));
				Assert.IsTrue(IsSetVisible(GetControl(formInsPlan,"panelOrthInfo")));
				Assert.IsTrue(IsSetVisible(GetControl(formInsPlan,"gridBenefits")));
				Assert.AreEqual("Window Dental G",GetControl(formInsPlan,"textCarrier").Text);
			});
		}

		///<summary>The older eligibility request, word for word: the patient is a child on somebody else's subscription, and is their own guarantor. The payer is asked about the subscriber, whose ID the request
		///has, not about the guarantor, and the receiver has its own first and last name. Only the text is made here.</summary>
		[TestMethod]
		public void OlderEligibilityRequest_SaysWhoIsWho() {
			Fixture fixture=InsertFixture("Window Dental Q");
			Patient patientSubscriber=InsertFixture("Window Dental Sub").Patient;
			Patient patientOld=patientSubscriber.Copy();
			patientSubscriber.LName="Subscriber";
			patientSubscriber.Gender=PatientGender.Female;
			patientSubscriber.Birthdate=new DateTime(1979,1,2);
			Patients.Update(patientSubscriber,patientOld);
			fixture.InsSub.Subscriber=patientSubscriber.PatNum;
			InsSubs.Update(fixture.InsSub);
			fixture.PatPlan.Relationship=Relat.Child;
			PatPlans.Update(fixture.PatPlan);
			long provNumDefault=PrefC.GetLong(PrefName.PracticeDefaultProv);
			Provider provider=new Provider() { Abbr="Older",FName="Dora",LName="Default",NationalProvID="1234567893",Specialty=8 };
			Providers.Insert(provider);
			Providers.RefreshCache();
			try {
				Prefs.UpdateLong(PrefName.PracticeDefaultProv,provider.ProvNum);
				Prefs.RefreshCache();
				RunSta("en-US",() => {
					using FormInsPlan formInsPlan=OpenWindow(fixture);
					GetControl(formInsPlan,"textElectID").Text="06126";
					string practicePhone=PrefC.GetString(PrefName.PracticePhone);
					if(practicePhone.Length==10 && TelephoneNumbers.IsFormattingAllowed()) {
						practicePhone=practicePhone.Substring(0,3)+"-"+practicePhone.Substring(3,3)+"-"+practicePhone.Substring(6);
					}
					string address="<Address><Name><FirstName>Dora</FirstName><LastName>Default</LastName></Name>"
						+MakeElement("AddressLine1",PrefC.GetString(PrefName.PracticeAddress))+MakeElement("AddressLine2",PrefC.GetString(PrefName.PracticeAddress2))
						+MakeElement("Phone",practicePhone)+MakeElement("City",PrefC.GetString(PrefName.PracticeCity))+MakeElement("State",PrefC.GetString(PrefName.PracticeST))
						+MakeElement("Zip",PrefC.GetString(PrefName.PracticeZip))+"</Address><NPI>1234567893</NPI><Credential><Type>TJ</Type><Value>123456789</Value></Credential>"
						+"<TaxonomyCode>1223P0221X</TaxonomyCode>";
					string end="<SubscriberID>"+fixture.InsSub.SubscriberID+"</SubscriberID><RelationshipCode>19</RelationshipCode>";
					Assert.AreEqual("<EligRequest xmlns:xsi=\"http://www.w3.org/2001/XMLSchema-instance\" xsi:noNamespaceSchemaLocation=\"D:\\eligreq.xsd\">"
						+"<AuthInfo><UserName>login</UserName><Password>word</Password></AuthInfo><InformationReceiver>"+address+"</InformationReceiver><Payer><PayerNEIC>06126</PayerNEIC></Payer>"
						+"<Patient><Name><FirstName>"+fixture.Patient.FName+"</FirstName><LastName>Synthetic</LastName></Name><DOB>01/01/1980</DOB>"+end+"<Gender>M</Gender></Patient>"
						+"<Subscriber><Name><FirstName>"+patientSubscriber.FName+"</FirstName><LastName>Subscriber</LastName></Name><DOB>01/02/1979</DOB>"+end+"<Gender>F</Gender></Subscriber>"
						+"<RenderingProvider>"+address+"</RenderingProvider></EligRequest>",MakeOlderRequest(formInsPlan));
				});
			}
			finally {
				Prefs.UpdateLong(PrefName.PracticeDefaultProv,provNumDefault);
				Prefs.RefreshCache();
			}
		}

		///<summary>By the relationship chosen in the window, whatever language it is shown in. It was 34, "other", for everybody.</summary>
		[TestMethod]
		public void OlderEligibilityRequest_HasTheRelationshipChosen() {
			Fixture fixture=InsertFixture("Window Dental R");
			RunSta("en-US",() => {
				using FormInsPlan formInsPlan=OpenWindow(fixture);
				OpenPmsDental.UI.ComboBox comboRelationship=GetField<OpenPmsDental.UI.ComboBox>(formInsPlan,"comboRelationship");
				foreach((int index,string code) in new[] { ((int)Relat.Self,"18"),((int)Relat.Spouse,"01"),((int)Relat.Child,"19"),((int)Relat.SignifOther,"34"),(-1,"34") }) {
					comboRelationship.SelectedIndex=index;
					StringAssert.Contains(MakeOlderRequest(formInsPlan),"<RelationshipCode>"+code+"</RelationshipCode>");
				}
			});
		}

		///<summary>With what the window itself reads for it.</summary>
		private static string MakeOlderRequest(FormInsPlan formInsPlan) {
			object Call(string name,params object[] arrayParameters) => typeof(FormInsPlan).GetMethod(name,BindingFlags.Instance|BindingFlags.NonPublic).Invoke(formInsPlan,arrayParameters);
			return (string)Call("PrepareEligibilityRequestDentalXchange","login","word",Call("ReadEligibilityValues"));
		}

		///<summary>An element whose text is empty, as InnerText="" leaves it: with an end tag.</summary>
		private static string MakeElement(string name,string text) {
			return "<"+name+">"+System.Security.SecurityElement.Escape(text)+"</"+name+">";
		}

		///<summary>A plan picked from the list that was never verified showed the "last verified" date of the plan before it (READS-INS).</summary>
		[TestMethod]
		public void PlanPicked_ThatWasNeverVerified_ShowsNoDate() {
			Fixture fixture=InsertFixture("Window Dental Verified");
			Fixture fixturePicked=InsertFixture("Window Dental Never");
			InsVerifies.Upsert(fixture.InsPlan.PlanNum,VerifyTypes.InsuranceBenefit);
			InsVerifies.SetDateLastVerified(fixture.InsPlan.PlanNum,VerifyTypes.InsuranceBenefit,new DateTime(2026,5,6));
			RunSta("en-US",() => {
				using FormInsPlan formInsPlan=OpenWindow(fixture);
				Control control=GetControl(formInsPlan,"textDateLastVerifiedBenefits");
				Assert.AreEqual("5/6/2026",control.Text);
				//What butPick_Click does with the plan picked.
				void SetField(string name,object value) => typeof(FormInsPlan).GetField(name,BindingFlags.Instance|BindingFlags.NonPublic).SetValue(formInsPlan,value);
				SetField("_insPlan",fixturePicked.InsPlan);
				SetField("_insPlanEditData",InsPlanEditData.Read(new InsPlanEditKeys(fixturePicked.InsPlan.PlanNum,fixture.InsSub.InsSubNum,fixture.PatPlan.PatPlanNum)));
				typeof(FormInsPlan).GetMethod("FillFormWithPlanCur",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(formInsPlan,new object[] { true });
				Assert.AreEqual("Window Dental Never",GetControl(formInsPlan,"textCarrier").Text);
				Assert.AreEqual("",control.Text);
				Assert.AreEqual(DateTime.MinValue,GetField<DateTime>(formInsPlan,"_dateTimeInsPlanLastVerified"));
			});
		}

		[TestMethod]
		public void ImportBenefits_ShowsWhenTrojanOrIapIsEnabled() {
			Fixture fixture=InsertFixture("Window Dental H");
			foreach(ProgramName programName in new[] { ProgramName.Trojan,ProgramName.IAP }) {
				Program program=Programs.GetCur(programName);
				Assert.IsNotNull(program,programName+" has no program row.");
				SetProgramEnabled(program,true);
				try {
					RunSta("en-US",() => {
						using FormInsPlan formInsPlan=OpenWindow(fixture);
						Assert.IsTrue(IsSetVisible(GetControl(formInsPlan,"groupBox1")),programName+": Import Benefits is hidden.");
						Assert.AreEqual(programName==ProgramName.Trojan,IsSetVisible(GetControl(formInsPlan,"textTrojanID")),programName.ToString());
					});
					//From Lists > Insurance Plans (no subscriber) the IAP button is hidden, so only Trojan's read-only ID keeps the group.
					RunSta("en-US",() => {
						using FormInsPlan formInsPlan=new FormInsPlan(fixture.InsPlan,null,null);
						typeof(Form).GetMethod("OnLoad",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(formInsPlan,new object[] { EventArgs.Empty });
						Assert.AreEqual(programName==ProgramName.Trojan,IsSetVisible(GetControl(formInsPlan,"groupBox1")),programName+" without subscriber");
					});
				}
				finally {
					SetProgramEnabled(program,false);
				}
			}
		}

		private static void SetProgramEnabled(Program program,bool isEnabled) {
			Program programOld=program.Copy();
			program.Enabled=isEnabled;
			Programs.Update(program,programOld);
			Cache.Refresh(InvalidType.Programs);
		}

		[TestMethod]
		public void UsOffice_PlanNoteMovesDownAndTheGridGrows() {
			Fixture fixture=InsertFixture("Window Dental B");
			RunSta("en-US",() => {
				using FormInsPlan formInsPlan=OpenWindow(fixture);
				Control panelPlan=GetControl(formInsPlan,"panelPlan");
				Control gridBenefits=GetControl(formInsPlan,"gridBenefits");
				Control butBenefits=GetControl(formInsPlan,"butBenefits");
				Control label18=GetControl(formInsPlan,"label18");
				Control textPlanNote=GetControl(formInsPlan,"textPlanNote");
				//UI-12 round 3 (the layout script tools/UiFit/hand/FormInsPlan.py, owner-approved): the panels are 736 high in the designer and end
				//8 px below the columns' content, where the Canadian group ends; the grid is 332 high and grows by the Canadian group's 89 px
				//(its 81 and the 8 above it).
				float scale=panelPlan.Height/736f;//the designer height; works at any dpi or zoom
				Assert.IsTrue(Math.Abs(textPlanNote.Bottom-(panelPlan.Bottom-8*scale))<=2,"The plan note should end with the columns' content: "+textPlanNote.Bottom+" "+panelPlan.Bottom);
				Assert.IsTrue(Math.Abs(gridBenefits.Height-(332+89)*scale)<=3,"Grid height "+gridBenefits.Height);
				Assert.IsTrue(gridBenefits.Bottom<=butBenefits.Top);
				Assert.IsTrue(gridBenefits.Bottom<=label18.Top);
				Assert.IsTrue(butBenefits.Bottom<=textPlanNote.Top);
				Assert.IsTrue(label18.Bottom<=textPlanNote.Top);
				Assert.AreEqual(gridBenefits.Left,textPlanNote.Left);
			});
		}

		[TestMethod]
		public void CanadianOffice_ShowsTheCanadianFields_WithoutMovingThePlanNote() {
			Fixture fixture=InsertFixture("Window Dental C");
			RunSta("en-CA",() => {
				using FormInsPlan formInsPlan=OpenWindow(fixture);
				Control groupCanadian=GetControl(formInsPlan,"groupCanadian");
				Control textPlanNote=GetControl(formInsPlan,"textPlanNote");
				Control gridBenefits=GetControl(formInsPlan,"gridBenefits");
				Assert.IsTrue(IsSetVisible(groupCanadian));
				Assert.IsTrue(textPlanNote.Bottom<=groupCanadian.Top,"The plan note overlaps the Canadian fields.");
				Assert.IsTrue(gridBenefits.Bottom<=textPlanNote.Top);
				foreach(string name in new[] { "textPlanFlag","checkIsPMP","textCanadianDiagCode","textCanadianInstCode" }) {
					Control control=GetControl(formInsPlan,name);
					Assert.AreEqual("groupCanadian",control.Parent.Name,name);
					Assert.IsTrue(IsSetVisible(control),name);
				}
				Assert.AreEqual("Dependant Code",GetControl(formInsPlan,"labelPatID").Text);
				Assert.IsTrue(IsSetVisible(GetControl(formInsPlan,"textDivisionNo")));
			});
		}

		[TestMethod]
		public void OrthoOn_ShowsTheOrthoGroup_AndItsRulesStillApply() {
			Prefs.UpdateBool(PrefName.OrthoEnabled,true);
			try {
				Fixture fixture=InsertFixture("Window Dental D");
				RunSta("en-US",() => {
					using FormInsPlan formInsPlan=OpenWindow(fixture);
					Assert.IsTrue(IsSetVisible(GetControl(formInsPlan,"groupOrtho")));
					Assert.IsTrue(IsSetVisible(GetControl(formInsPlan,"butPatOrtho")));
					Assert.AreEqual("panelOrtho",GetControl(formInsPlan,"comboOrthoClaimType").Parent.Name);
					//SetEnabledOrtho still runs over panelOrtho: with Initial Claim Only, the periodic fields are off.
					Assert.AreEqual(0,GetField<OpenPmsDental.UI.ComboBox>(formInsPlan,"comboOrthoClaimType").SelectedIndex);
					Assert.IsFalse(GetControl(formInsPlan,"comboOrthoAutoProcPeriod").Enabled);
					Assert.IsFalse(GetControl(formInsPlan,"butPickOrthoProc").Enabled);
				});
			}
			finally {
				Prefs.UpdateBool(PrefName.OrthoEnabled,false);
			}
		}

		[TestMethod]
		public void Window_PaintsCompletely_UsAndCanadaWithOrtho() {
			//Paints the whole window into a bitmap (every control's own painting runs) and keeps the pictures in the test folder, Snapshots\, for
			//a person to look at. The Canadian office with ortho on is the fullest the window gets.
			string folder=System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"Snapshots");
			System.IO.Directory.CreateDirectory(folder);
			Fixture fixture=InsertFixture("Snapshot Dental");
			foreach(bool isCanadaWithOrtho in new[] { false,true }) {
				Prefs.UpdateBool(PrefName.OrthoEnabled,isCanadaWithOrtho);
				try {
					RunSta(isCanadaWithOrtho ? "en-CA" : "en-US",() => {
						//Printing a window reaches only child windows that are shown, so this one is shown, far off any screen, for a moment.
						using FormInsPlan formInsPlan=new FormInsPlan(fixture.InsPlan,fixture.PatPlan,fixture.InsSub);
						formInsPlan.StartPosition=FormStartPosition.Manual;
						formInsPlan.Location=new Point(-20000,-20000);
						formInsPlan.Show();//raises Load once, as ShowDialog would
						Application.DoEvents();
						using Bitmap bitmap=new Bitmap(formInsPlan.Width,formInsPlan.Height);
						using(Graphics g=Graphics.FromImage(bitmap)) {
							IntPtr hdc=g.GetHdc();
							try {
								PrintWindow(formInsPlan.Handle,hdc,PW_RENDERFULLCONTENT);
							}
							finally {
								g.ReleaseHdc(hdc);
							}
						}
						formInsPlan.Hide();
						bitmap.Save(System.IO.Path.Combine(folder,isCanadaWithOrtho ? "FormInsPlan-Canada-Ortho.png" : "FormInsPlan-US.png"),
							System.Drawing.Imaging.ImageFormat.Png);
						//Something was painted in every column: the bitmap is not one flat color.
						HashSet<int> hashSetColors=new HashSet<int>();
						for(int x=0;x<bitmap.Width;x+=7) {
							for(int y=0;y<bitmap.Height;y+=7) {
								hashSetColors.Add(bitmap.GetPixel(x,y).ToArgb());
							}
						}
						Assert.IsTrue(hashSetColors.Count>5,"The window painted almost nothing.");
					});
				}
				finally {
					Prefs.UpdateBool(PrefName.OrthoEnabled,false);
				}
			}
		}

		[TestMethod]
		public void WriteOffOverrides_ShowTheNewWording_AndHelp() {
			Fixture fixture=InsertFixture("Window Dental E");
			RunSta("en-US",() => {
				using FormInsPlan formInsPlan=OpenWindow(fixture);
				OpenPmsDental.UI.ComboBox comboExclusionFeeRule=GetField<OpenPmsDental.UI.ComboBox>(formInsPlan,"comboExclusionFeeRule");
				List<string> listItems=new List<string>();
				for(int i=0;i<comboExclusionFeeRule.Items.Count;i++) {
					listItems.Add(comboExclusionFeeRule.Items.GetTextShowingAt(i));
				}
				CollectionAssert.AreEqual(new[] { "Practice Default","Do Nothing","Use Standard Provider Fee" },listItems);
				//In enum order, so the handler's cast of the index still gives the stored value.
				Assert.AreEqual((int)ExclusionRule.UseUcrFee,comboExclusionFeeRule.SelectedIndex);
				Assert.AreEqual(ExclusionRule.UseUcrFee,comboExclusionFeeRule.GetSelected<ExclusionRule>());
				ToolTip toolTip=GetField<ToolTip>(formInsPlan,"toolTip1");
				Assert.AreEqual(InsPlanWriteOffL.GetExclusionsHelp(),toolTip.GetToolTip(comboExclusionFeeRule));
				Assert.AreEqual(InsPlanWriteOffL.GetExclusionsHelp(),toolTip.GetToolTip(GetControl(formInsPlan,"label11")));
				Assert.AreEqual(InsPlanWriteOffL.GetAnnualMaxHelp(),toolTip.GetToolTip(GetControl(formInsPlan,"comboBoxZeroWriteOffsOnAnnualMaxLimitation")));
				Assert.AreEqual(InsPlanWriteOffL.GetFreqOrAgingHelp(),toolTip.GetToolTip(GetControl(formInsPlan,"comboZeroWriteOffsOnLimitationOrAging")));
				Assert.AreEqual(InsPlanWriteOffL.GetClaimsUseStandardFeeHelp(),toolTip.GetToolTip(GetControl(formInsPlan,"checkClaimsUseUCR")));
				Assert.AreEqual("Claims show standard fee, not billed fee",GetControl(formInsPlan,"checkClaimsUseUCR").Text);
			});
		}

		[TestMethod]
		public void EmployerAndCarrierDropDowns_OpenRightBelowTheirTextBoxes() {
			Fixture fixture=InsertFixture("Window Dental F");
			RunSta("en-US",() => {
				using FormInsPlan formInsPlan=OpenWindow(fixture);
				foreach(string[] arrayPair in new[] { new[] { "_listBoxEmps","textEmployer" },new[] { "_listBoxCarriers","textCarrier" } }) {
					Control listBox=GetControl(formInsPlan,arrayPair[0]);
					Control textBox=GetControl(formInsPlan,arrayPair[1]);
					//The text box's bottom left corner in the drop-down's container (the window's client panel), summed up the container chain.
					Point pointBelow=new Point(textBox.Left,textBox.Bottom);
					for(Control controlParent=textBox.Parent;controlParent!=listBox.Parent;controlParent=controlParent.Parent) {
						Assert.IsNotNull(controlParent,arrayPair[1]+" is not inside the drop-down's container.");
						pointBelow.Offset(controlParent.Left,controlParent.Top);
					}
					Assert.IsTrue(Math.Abs(listBox.Left-pointBelow.X)<=2 && Math.Abs(listBox.Top-pointBelow.Y)<=2,
						arrayPair[0]+" opens at "+listBox.Location+", the text box ends at "+pointBelow);
				}
			});
		}

		[TestMethod]
		public void EmployerTyped_TheSuggestionsShow_EachNameReadable() {
			//FB-4d (docs/specs/fb4-revisions.md, section 5, item 4): staff report the employer suggestions do not show. The window is shown off
			//screen, two letters are typed into Employer (its KeyUp, as a key does), and the list is checked as a person would see it: shown,
			//on top at its place, with every matching employer, tall enough for its rows; the picture goes to Snapshots\ for a person.
			Fixture fixture=InsertFixture("Window Dental E");
			foreach(string empName in new[] { "Example Bakery","Example Manufacturing","Sample Works" }) {
				Employers.Insert(new Employer { EmpName=empName,Address="",Address2="",City="",State="",Zip="",Phone="" });
			}
			Employers.RefreshCache();
			string folder=System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"Snapshots");
			System.IO.Directory.CreateDirectory(folder);
			RunSta("en-US",() => {
				using FormInsPlan formInsPlan=new FormInsPlan(fixture.InsPlan,fixture.PatPlan,fixture.InsSub);
				formInsPlan.StartPosition=FormStartPosition.Manual;
				formInsPlan.Location=new Point(-20000,-20000);
				formInsPlan.Show();
				Application.DoEvents();
				TextBox textEmployer=(TextBox)GetControl(formInsPlan,"textEmployer");
				textEmployer.Focus();
				textEmployer.Text="Ex";
				textEmployer.SelectionStart=2;
				typeof(FormInsPlan).GetMethod("textEmployer_KeyUp",BindingFlags.Instance|BindingFlags.NonPublic)
					.Invoke(formInsPlan,new object[] { textEmployer,new KeyEventArgs(Keys.X) });
				Application.DoEvents();
				OpenPmsDental.UI.ListBox listBox=(OpenPmsDental.UI.ListBox)GetControl(formInsPlan,"_listBoxEmps");
				using Bitmap bitmap=new Bitmap(formInsPlan.Width,formInsPlan.Height);
				using(Graphics g=Graphics.FromImage(bitmap)) {
					IntPtr hdc=g.GetHdc();
					try {
						PrintWindow(formInsPlan.Handle,hdc,PW_RENDERFULLCONTENT);
					}
					finally {
						g.ReleaseHdc(hdc);
					}
				}
				bitmap.Save(System.IO.Path.Combine(folder,"FormInsPlan-employer-typed.png"),System.Drawing.Imaging.ImageFormat.Png);
				string state="visible "+listBox.Visible+", items "+listBox.Items.Count+", bounds "+listBox.Bounds+", parent "+listBox.Parent?.Name
					+", index "+listBox.Parent?.Controls.GetChildIndex(listBox)+", focus "+(formInsPlan.ActiveControl?.Name??"none");
				Console.WriteLine(state);
				Assert.IsTrue(listBox.Visible,"The suggestions show: "+state);
				Assert.AreEqual(2,listBox.Items.Count,"Both employers starting with Ex: "+state);
				Point pointCenter=new Point(listBox.Left+listBox.Width/2,listBox.Top+Math.Min(listBox.Height/2,5));
				Assert.AreSame(listBox,listBox.Parent.GetChildAtPoint(pointCenter,GetChildAtPointSkip.Invisible),"Nothing covers the list: "+state);
				int heightRows=listBox.Items.Count*listBox.Font.Height;
				Assert.IsTrue(listBox.ClientSize.Height>=heightRows,"Every name has its row: the list is "+listBox.ClientSize.Height+" px for "
					+listBox.Items.Count+" rows of "+listBox.Font.Height+" px ("+state+")");
				formInsPlan.Hide();
			});
		}

		[TestMethod]
		public void Drop_LogsThePlanNumInTheAuditText() {
			Fixture fixture=InsertFixture("Same Name Dental");
			Fixture fixtureOther=InsertFixture("Same Name Dental");//a second plan with the same carrier name
			bool isDropped=false;
			RunSta("en-US",() => {
				using FormInsPlan formInsPlan=OpenWindow(fixture);
				MethodInfo methodDrop=typeof(FormInsPlan).GetMethod("DropClickHelper",BindingFlags.Instance|BindingFlags.NonPublic);
				isDropped=(bool)methodDrop.Invoke(formInsPlan,null);
			});
			Assert.IsTrue(isDropped);
			Assert.IsNull(PatPlans.GetByPatPlanNum(fixture.PatPlan.PatPlanNum));
			DataTable table=GetSecurityLogs(EnumPermType.InsPlanEdit,fixture.InsPlan.PlanNum);
			Assert.AreEqual(1,table.Rows.Count);
			Assert.AreEqual("The insurance plan for the carrier Same Name Dental (plan #"+fixture.InsPlan.PlanNum+") was dropped.",
				table.Rows[0]["LogText"].ToString());
			Assert.AreNotEqual(fixture.InsPlan.PlanNum,fixtureOther.InsPlan.PlanNum);
			Assert.IsNotNull(PatPlans.GetByPatPlanNum(fixtureOther.PatPlan.PatPlanNum),"The other plan was dropped too.");
		}

		[TestMethod]
		public void Drop834Import_LogsThePlanNumAndTheCarrierName() {
			Fixture fixture=InsertFixture("Import Dental");
			MethodInfo methodDropPlan=typeof(EtransL).GetMethod("DropPlan",BindingFlags.Static|BindingFlags.NonPublic);
			Assert.IsNotNull(methodDropPlan,"EtransL.DropPlan is gone.");
			methodDropPlan.Invoke(null,new object[] { fixture.PatPlan,fixture.InsPlan,fixture.InsSub,fixture.Carrier });
			Assert.IsNull(PatPlans.GetByPatPlanNum(fixture.PatPlan.PatPlanNum));
			DataTable table=GetSecurityLogs(EnumPermType.InsPlanDropPat,fixture.InsPlan.PlanNum);
			Assert.AreEqual(1,table.Rows.Count);
			string logText=table.Rows[0]["LogText"].ToString();
			StringAssert.Contains(logText,"carrier 'Import Dental' (plan #"+fixture.InsPlan.PlanNum+")");
			StringAssert.Contains(logText,"from Import Ins Plans 834.");
		}
	}
}
