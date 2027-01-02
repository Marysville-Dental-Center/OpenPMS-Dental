// An eForm's answer to an allergy or a problem that is neither a clear Yes nor a clear No (EFormYesNo): the import window lists it without a tick, in the patient's words, and Import asks as long as
// nobody has decided. Tools and database: FormImportStopsDbTests.cs. Synthetic data only.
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

namespace BPROCTests {
	public partial class FormImportStopsDbTests {
		private const string UNDECIDED="neither a clear Yes nor a clear No";
		private const string NONE="Make these inactive:";
		private const string WRONG="Is the form wrong?";
		private const string MARK="Nothing will be entered in the chart. Mark this form as imported?";

		private static EFormField Radio(string dbLink,string vis,string db,string value) {
			return new EFormField { FieldType=EnumEFormFieldType.RadioButtons,DbLink=dbLink,PickListVis=vis,PickListDb=db,ValueString=value,ValueLabel="" };
		}

		///<summary>Opens the window, acts and presses Import. isGoingOn: the answer to the question about what nobody has decided; else it gets what Enter gives. Returns what was said.</summary>
		private static List<string> PressImport(EForm? eForm,bool isGoingOn=false,Action<FormSheetImport,GridOD>? action=null,Sheet? sheet=null) {
			bool isNoFirst=true;
			List<string> listSaid=WindowRig.Run(() => {
				using FormSheetImport formSheetImport=new FormSheetImport { EFormCur=eForm,SheetCur=sheet };
				Assert.AreNotEqual(IntPtr.Zero,formSheetImport.Handle);
				WindowRig.Call(formSheetImport,"FormSheetImport_Load");
				action?.Invoke(formSheetImport,WindowRig.Get<GridOD>(formSheetImport,"gridMain"));
				WindowRig.Call(formSheetImport,"butImport_Click");
			},form => {
				foreach(string text in new[] { UNDECIDED,MARK,NONE,WRONG }) {
					if(TryAnswer(form,text,isGoingOn,out bool isNo)) {
						isNoFirst=isNoFirst && isNo;
						return true;
					}
				}
				return false;
			});
			Assert.IsTrue(isNoFirst,"The question begins at No.");
			return listSaid;
		}

		///<summary>Answers a question with Yes and No that has this text: Yes, or what Enter gives. isNoFirst: whether that is No.</summary>
		private static bool TryAnswer(Form form,string text,bool isYes,out bool isNoFirst) {
			IEnumerable<Control> GetAll(Control control) => control.Controls.Cast<Control>().SelectMany(x => GetAll(x).Prepend(x));
			Control? buttonYes=GetAll(form).FirstOrDefault(x => x is IButtonControl && x.Text=="&Yes");
			isNoFirst=form.AcceptButton is Control control && control.Text=="&No";
			if(buttonYes==null || !GetAll(form).Any(x => x.Text.Contains(text))) {
				return false;
			}
			form.BeginInvoke(new Action(() => (isYes ? (IButtonControl)buttonYes : form.AcceptButton!).PerformClick()));
			return true;
		}

		private bool HasAllergy(string name) {
			return Allergies.GetAll(_patNum,showInactive:false).Exists(x => AllergyDefs.GetDescription(x.AllergyDefNum)==name);
		}

		private bool HasProblem(string name) {
			return Diseases.Refresh(_patNum,showActiveOnly:true).Exists(x => DiseaseDefs.GetName(x.DiseaseDefNum)==name);
		}

		///<summary>The practice's own choices are read, whatever they store; what contradicts itself or says something else is not ticked.</summary>
		[TestMethod]
		[DataRow("Yes|No","Yes|No","Yes","(add) | X")]
		[DataRow("Yes|No","1|0","1","(add) | X")]
		[DataRow("Yes|No","Y|N","Y","(add) | X")]
		[DataRow("Ja|Nein","Y|N","Y","(add) | X")]
		[DataRow("Yes|No","1|0","0","")]
		[DataRow("Yes|No","Y|N","","")]
		[DataRow("Ja|Nein","1|0","1","(the form says: Ja) | ")]
		[DataRow("No|Yes","Y|N","Y","(the form says: No, stored as Y) | ")]
		[DataRow("No|Yes","Y|N","N","(the form says: Yes, stored as N) | ")]
		[DataRow("Yes|No|Not sure","Y|N|U","U","(the form says: Not sure) | ")]
		public void EForm_AnAnswer_IsReadByItsOwnChoices(string vis,string db,string value,string expected) {
			(string allergy,string problem)=(Unique("Latex"),Unique("Asthma"));
			GetAllergyDefNum(allergy);
			GetDiseaseDefNum(problem);
			Import(NewEForm(Radio("allergy:"+allergy,vis,db,value),Radio("problem:"+problem,vis,db,value)),action:(form,grid) => {
				foreach(string name in new[] { allergy,problem }) {
					Assert.AreEqual(expected,string.Join("",grid.ListGridRows.Where(x => x.Cells[2].Text==name).Select(x => x.Cells[3].Text+" | "+x.Cells[4].Text)),name);
				}
			},isImported:false);
		}

		///<summary>Beside an answer that is imported: one question, which begins at No, names what nobody has decided; with No nothing is imported. A tick, or staff's own answer, decides, and then nothing is asked.</summary>
		[TestMethod]
		public void EForm_Import_AsksAboutWhatNobodyHasDecided() {
			(string allergy,string problem,string clear)=(Unique("Latex"),Unique("Asthma"),Unique("Pollen"));
			GetAllergyDefNum(allergy);
			GetAllergyDefNum(clear);
			GetDiseaseDefNum(problem);
			EForm eForm=NewEForm(Field("allergy:"+clear,"X"),Radio("allergy:"+allergy,"Ja|Nein","","Ja"),Radio("problem:"+problem,"No|Yes","Y|N","Y"));
			string said=string.Join("\r\n",PressImport(eForm));
			StringAssert.Contains(said,"Allergy: "+allergy+" (the form says: Ja)");
			StringAssert.Contains(said,"Problem: "+problem+" (the form says: No, stored as Y)");
			StringAssert.Contains(said,"To answer No, or Yes, double-click the row in the column Import Value, and choose it in the small window.");
			Assert.IsFalse(HasAllergy(clear),"Answered No: nothing is imported, and the form stays open.");
			PressImport(eForm,isGoingOn:true);
			Assert.IsTrue(HasAllergy(clear) && !HasAllergy(allergy) && !HasProblem(problem));
			TestInitialize();//another patient
			eForm.PatNum=_patNum;
			List<string> listSaid=PressImport(eForm,action:(form,grid) => {
				Click(form,grid,x => x.Cells[2].Text==allergy);
				Assert.AreEqual("(add) | X",string.Join("",grid.ListGridRows.Where(x => x.Cells[2].Text==allergy).Select(x => x.Cells[3].Text+" | "+x.Cells[4].Text)));
				Answer(form,grid,x => x.Cells[2].Text==problem,YN.No);
			});
			Assert.IsFalse(listSaid.Exists(x => x.Contains(UNDECIDED)),string.Join("\r\n",listSaid));
			Assert.IsTrue(HasAllergy(clear) && HasAllergy(allergy) && !HasProblem(problem));
			Assert.AreEqual(1,CountImports());
			Import(eForm,action:(form,grid) => {//a tick that is taken away again, and Unknown, leave it open
				Answer(form,grid,x => x.Cells[1].Text==allergy,YN.Yes);//the chart has it now, and the same form's answer may be a No
				Click(form,grid,x => x.Cells[2].Text==problem);
				Click(form,grid,x => x.Cells[2].Text==problem);
				Assert.AreEqual("(the form says: No, stored as Y)",grid.ListGridRows.Single(x => x.Cells[2].Text==problem).Cells[3].Text);
				Assert.IsTrue((bool)typeof(FormSheetImport).GetMethod("HasUndecided",MEMBER)!.Invoke(form,null)!);
				Answer(form,grid,x => x.Cells[2].Text==problem,YN.No);
				Assert.IsFalse((bool)typeof(FormSheetImport).GetMethod("HasUndecided",MEMBER)!.Invoke(form,null)!);
				Answer(form,grid,x => x.Cells[2].Text==problem,YN.Unknown);
				Assert.IsTrue((bool)typeof(FormSheetImport).GetMethod("HasUndecided",MEMBER)!.Invoke(form,null)!);
			},isImported:false);
		}

		///<summary>The form has nothing else: Import names it where it said only that nothing is set for import.</summary>
		[TestMethod]
		public void EForm_Import_WithNothingElse_NamesIt() {
			string allergy=Unique("Latex");
			string said=string.Join("\r\n",PressImport(NewEForm(Radio("allergy:"+allergy,"Ja|Nein","1|0","1")),isGoingOn:true));
			StringAssert.Contains(said,"No rows are set for import.");
			StringAssert.Contains(said,"Allergy: "+allergy+" (the form says: Ja)");
			Assert.AreEqual(0,CountImports());
		}

		///<summary>Staff answer all of them, and no answer changes the chart: the form can be marked as imported, which ends its waiting. The question begins at No, and with No all is as it was.</summary>
		[TestMethod]
		[DataRow(1)]
		[DataRow(3)]
		public void EForm_AllAnsweredNo_CanBeMarkedAsImported(int count) {
			string[] arrayNames=Enumerable.Range(0,count).Select(x => Unique("Latex"+x)).ToArray();
			EForm eForm=NewEForm(arrayNames.Select((x,i) => Radio((i==2 ? "problem:" : "allergy:")+x,"Ja|Nein","1|0","0")).ToArray());
			void AnswerNo(FormSheetImport form,GridOD grid) {
				foreach(string name in arrayNames) {
					Answer(form,grid,x => x.Cells[2].Text==name,YN.No);
				}
				WindowRig.Call(form,"FillGrid");
				Assert.AreEqual(count,grid.ListGridRows.Count(x => x.Cells[3].Text.StartsWith("(no)",StringComparison.Ordinal) && x.Cells[4].Text==""));
			}
			string said=string.Join("\r\n",PressImport(eForm,action:AnswerNo));
			StringAssert.Contains(said,MARK);
			foreach(string name in arrayNames) {
				StringAssert.Contains(said,name+" (the form says: Nein): No");
			}
			Assert.IsFalse(said.Contains("Done."),said);
			Assert.AreEqual(0,CountImports());
			said=string.Join("\r\n",PressImport(eForm,isGoingOn:true,action:AnswerNo));
			StringAssert.Contains(said,"Done.");
			Assert.AreEqual(1,CountImports());
			Assert.AreEqual(0,Allergies.GetAll(_patNum,showInactive:true).Count+Diseases.Refresh(_patNum,showActiveOnly:false).Count);
			if(count>1) {//one is open: named, and nothing is marked
				said=string.Join("\r\n",PressImport(eForm,isGoingOn:true,action:(form,grid) => Answer(form,grid,x => x.Cells[2].Text==arrayNames[0],YN.No)));
				Assert.IsTrue(said.Contains(UNDECIDED) && said.Contains(arrayNames[1]) && !said.Contains(arrayNames[0]) && !said.Contains(MARK),said);
				Assert.AreEqual(1,CountImports());
			}
		}

		///<summary>Staff's Yes to what the chart has changes nothing either. Unknown opens the row again, and it can be set inactive as before. A None that is no check mark can't be answered, and doesn't keep the form.</summary>
		[TestMethod]
		public void EForm_AYesToWhatTheChartHas_AndAnUnclearNone_CanBeMarkedAsImported() {
			string name=Unique("Latex");
			Allergy allergy=NewAllergy(name);
			EForm eForm=NewEForm(Radio("allergy:"+name,"Ja|Nein","1|0","1"),Field("problemsNone","Ja"));
			string said=string.Join("\r\n",PressImport(eForm,isGoingOn:true,action:(form,grid) => {
				Answer(form,grid,x => x.Cells[1].Text==name,YN.Yes);
				Answer(form,grid,x => x.Cells[1].Text==name,YN.Unknown);
				WindowRig.Call(form,"FillGrid");
				Assert.AreEqual(name+" | (the form says: Ja) | (tick to mark inactive) | ",GetRow(grid,name));
				Answer(form,grid,x => x.Cells[1].Text==name,YN.Yes);
				WindowRig.Call(form,"FillGrid");
				Assert.AreEqual(name+" | (the form says: Ja) | (yes, stays active) | ",GetRow(grid,name));
			}));
			StringAssert.Contains(said,"Allergy: "+name+" (the form says: Ja): Yes");
			StringAssert.Contains(said,"Problem: None (the form says: Ja)");
			Assert.AreEqual(1,CountImports());
			Assert.IsTrue(IsActive(allergy));
		}

		///<summary>Staff untick everything, or the chart has it all: the form can be marked. The question names what the patient said and nobody ticked. An eForm and a sheet.</summary>
		[TestMethod]
		[DataRow(true)]
		[DataRow(false)]
		public void NothingTicked_CanBeMarkedAsImported(bool isEForm) {
			string name=Unique("Latex");
			GetAllergyDefNum(name);
			EForm? eForm=isEForm ? NewEForm(Field("allergy:"+name,"X")) : null;
			Sheet? sheet=isEForm ? null : NewSheet(Box("allergy:"+name,"Y"));
			void Untick(FormSheetImport form,GridOD grid) => Click(form,grid,x => x.Cells.Take(3).Any(y => y.Text==name));
			int CountMarks() => Convert.ToInt32(DataCore.GetTable("SELECT COUNT(*) FROM securitylog WHERE PatNum="+_patNum).Rows[0][0]);
			int countBefore=CountMarks();
			string said=string.Join("\r\n",PressImport(eForm,sheet:sheet,action:Untick));
			Assert.IsTrue(said.Contains(MARK) && said.Contains("Not entered: "+name) && !said.Contains("Done."),said);
			Assert.AreEqual(countBefore,CountMarks(),"Answered No: nothing is marked.");
			said=string.Join("\r\n",PressImport(eForm,isGoingOn:true,action:Untick,sheet:sheet));
			StringAssert.Contains(said,"Done.");
			Assert.AreEqual(countBefore+1,CountMarks());
			Assert.IsFalse(HasAllergy(name));
			if(!isEForm) {
				return;
			}
			NewAllergy(name);//the chart has all of it: there is nothing to tick
			said=string.Join("\r\n",PressImport(eForm,isGoingOn:true));
			Assert.IsTrue(said.Contains(MARK) && !said.Contains(name),said);
			Assert.AreEqual(countBefore+2,CountMarks());
		}

		///<summary>A choice that the practice gave no stored value is stored as its word. The chart has no such value: the row shows the word, nothing is imported from it, and no message stands in the way.</summary>
		[TestMethod]
		public void EForm_AChoiceWithoutAStoredValue_StandsInItsRow() {
			EForm eForm=NewEForm(Radio("Position","Single|Married|Separated","Single|Married|","Separated"),Radio("StudentStatus","Full-time|Not any more","F|","Not any more"));
			List<string> listSaid=WindowRig.Run(() => {
				using FormSheetImport formSheetImport=new FormSheetImport { EFormCur=eForm };
				Assert.AreNotEqual(IntPtr.Zero,formSheetImport.Handle);
				WindowRig.Call(formSheetImport,"FormSheetImport_Load");
				GridOD gridOD=WindowRig.Get<GridOD>(formSheetImport,"gridMain");
				Assert.AreEqual("Separated |  | ",string.Join(" | ",gridOD.ListGridRows.Single(x => x.Cells[0].Text=="Position").Cells.Skip(2).Take(3).Select(x => x.Text)));
				Assert.AreEqual("Not any more |  | ",string.Join(" | ",gridOD.ListGridRows.Single(x => x.Cells[0].Text=="StudentStatus").Cells.Skip(2).Take(3).Select(x => x.Text)));
			});
			Assert.AreEqual(0,listSaid.Count,string.Join("\r\n",listSaid));
			eForm=NewEForm(Radio("Position","Single|Married","Single|Married","Bogus"));
			listSaid=WindowRig.Run(() => {
				using FormSheetImport formSheetImport=new FormSheetImport { EFormCur=eForm };
				Assert.AreNotEqual(IntPtr.Zero,formSheetImport.Handle);
				WindowRig.Call(formSheetImport,"FormSheetImport_Load");
			});
			StringAssert.Contains(listSaid.Single(),"Bogus is not a valid PatientPosition.");
		}

		private int CountImports() {
			return Convert.ToInt32(DataCore.GetTable("SELECT COUNT(*) FROM securitylog WHERE PatNum="+_patNum+" AND PermType="+(int)EnumPermType.EFormImport).Rows[0][0]);
		}

		///<summary>The chart has it, under its name or as Other: it may be a No, so it can be set inactive, and nothing is by itself. Staff's Yes leaves it and decides.</summary>
		[TestMethod]
		[DataRow(false)]
		[DataRow(true)]
		public void EForm_AnUnclearAnswer_ToWhatTheChartHas_StopsNothing(bool isOther) {
			(string nameAllergy,string nameProblem)=(Unique("Latex"),Unique("Asthma"));
			Allergy allergy=isOther ? NewAllergy("Other",nameAllergy) : NewAllergy(nameAllergy);
			Disease disease=isOther ? NewProblem("Other",nameProblem) : NewProblem(nameProblem);
			(string shownAllergy,string shownProblem)=isOther ? ("Other - "+nameAllergy,"Other - "+nameProblem) : (nameAllergy,nameProblem);
			EForm eForm=NewEForm(Radio("allergy:"+nameAllergy,"Ja|Nein","1|0","0"),Radio("problem:"+nameProblem,"No|Yes","Y|N","N"));
			CollectionAssert.AreEqual(new[] { "Stop "+disease.DiseaseNum },Import(eForm,action:(form,grid) => {
				Assert.AreEqual(shownAllergy+" | (the form says: Nein) | (tick to mark inactive) | ",GetRow(grid,shownAllergy));
				Assert.AreEqual(shownProblem+" | (the form says: Yes, stored as N) | (tick to mark inactive) | ",GetRow(grid,shownProblem));
				Assert.AreEqual(0,grid.ListGridRows.Count(x => x.Cells[2].Text==nameAllergy || x.Cells[2].Text==nameProblem),"Not offered a second time.");
				Answer(form,grid,x => x.Cells[1].Text==shownAllergy,YN.Yes);
				Click(form,grid,x => x.Cells[1].Text==shownProblem);
				Assert.IsFalse((bool)typeof(FormSheetImport).GetMethod("HasUndecided",MEMBER)!.Invoke(form,null)!);
			}));
			Assert.IsTrue(IsActive(allergy) && !IsActive(disease));
		}

		///<summary>None beside an unclear answer, and None that is itself no check mark: neither stops anything by itself.</summary>
		[TestMethod]
		public void EForm_None_BesideAnUnclearAnswer_OrUnclearItself_StopsNothing() {
			string nameAllergy=Unique("Latex");
			Allergy allergy=NewAllergy(nameAllergy);
			Allergy allergyOther=NewAllergy(Unique("Pollen"));
			Disease disease=NewProblem(Unique("Gout"));
			EForm eForm=NewEForm(Field("allergiesNone","X"),Radio("allergy:"+nameAllergy,"Ja|Nein","1|0","1"),Field("problemsNone","Ja"));
			Assert.AreEqual(0,Import(eForm,action:(form,grid) => {
				CollectionAssert.AreEqual(new[] { "None, and an allergy | " },GetNotes(grid));
				Assert.AreEqual(1,grid.ListGridRows.Count(x => x.Cells[2].Text=="None" && x.Cells[3].Text=="(the form says: Ja)" && x.Cells[4].Text==""));
			},isImported:false).Count);
			eForm.ListEFormFields.ForEach(x => x.AutoImport=true);
			EFormImport.ImportAutoFields(eForm,out List<string> listNotImported);
			CollectionAssert.IsSubsetOf(new[] { "Allergy not imported, to be decided: "+nameAllergy+" (the form says: Ja)","Problem not imported, to be decided: None (the form says: Ja)" },listNotImported,
				string.Join("\r\n",listNotImported));
			Assert.IsFalse(listNotImported.Exists(x => x.Contains("does not have them")),string.Join("\r\n",listNotImported));
			Assert.IsTrue(IsActive(allergy) && IsActive(allergyOther) && IsActive(disease));
		}

		///<summary>None alone ticks all that the chart has, and OK without looking took it all away. Import names them in one question that begins at No; with No all stays, also what else is ticked, and with Yes it does what it did.
		///A No to a single question, and None beside a name, ask nothing of it.</summary>
		[TestMethod]
		public void EForm_NoneAlone_AsksBeforeItStopsAll() {
			(string nameLatex,string namePenicillin,string nameProblem)=(Unique("Latex"),Unique("Penicillin"),Unique("Asthma"));
			Allergy[] arrayAllergies={ NewAllergy(nameLatex),NewAllergy(namePenicillin) };
			Disease disease=NewProblem("Other",nameProblem);
			string textAllergies="The form says that the patient has no allergies. Make these inactive: "+nameLatex+", "+namePenicillin+"?";
			string textProblems="The form says that the patient has no problems. Make these inactive: Other - "+nameProblem+"?";
			EForm eForm=NewEForm(Field("allergiesNone","X"),Typed("City","Newtown"));
			List<string> listSaid=PressImport(eForm,action:(form,grid) => Assert.AreEqual(nameLatex+" | None | (mark inactive) | X",GetRow(grid,nameLatex)));
			Assert.IsTrue(listSaid.Single().Contains(textAllergies) && !listSaid.Single().Contains("problems"),listSaid.Single());
			Assert.IsTrue(arrayAllergies.All(x => IsActive(x)));
			Assert.AreNotEqual("Newtown",Patients.GetPat(_patNum).City,"Nothing at all is imported.");
			Assert.AreEqual(0,CountImports());
			EForm eFormBoth=NewEForm(Field("allergiesNone","X"),Field("problemsNone","X"));
			listSaid=PressImport(eFormBoth);
			Assert.IsTrue(listSaid.Single().Contains(textAllergies) && listSaid.Single().Contains(textProblems),"One question for both: "+string.Join("\r\n",listSaid));
			void AnswerOneByOne(FormSheetImport form,GridOD grid) {
				Answer(form,grid,x => x.Cells[1].Text==nameLatex,YN.No);
				Answer(form,grid,x => x.Cells[1].Text==namePenicillin,YN.Yes);
				Click(form,grid,x => x.Cells[1].Text=="Other - "+nameProblem);
			}
			string textKept="The form says that the patient has no allergies, but the chart keeps: "+namePenicillin+".\r\nThe form says that the patient has no problems, but the chart keeps: Other - "+nameProblem+".";
			listSaid=PressImport(eFormBoth,action:AnswerOneByOne);
			Assert.IsTrue(!listSaid.Exists(x => x.Contains(NONE)) && listSaid.Single().Contains(textKept) && listSaid.Single().Contains(WRONG),string.Join("\r\n",listSaid));
			Assert.IsTrue(IsActive(arrayAllergies[0]) && CountImports()==0,"Nothing is done before staff say which of the two is wrong.");
			PressImport(eFormBoth,isGoingOn:true,action:AnswerOneByOne);
			StringAssert.Contains(GetLogTexts(),"The form says no allergies; the chart keeps: "+namePenicillin+".\r\nThe form says no problems; the chart keeps: Other - "+nameProblem+".");
			Assert.IsTrue(!IsActive(arrayAllergies[0]) && IsActive(arrayAllergies[1]) && IsActive(disease));
			listSaid=PressImport(eFormBoth,isGoingOn:true);
			Assert.AreEqual(1,listSaid.Count(x => x.Contains(NONE)));
			Assert.IsTrue(arrayAllergies.All(x => !IsActive(x)) && !IsActive(disease));
			Allergy allergy=NewAllergy(nameLatex);
			listSaid=PressImport(NewEForm(Field("allergy:"+nameLatex,"N",EnumEFormFieldType.RadioButtons)));
			Assert.IsFalse(listSaid.Exists(x => x.Contains(NONE)),string.Join("\r\n",listSaid));
			Assert.IsFalse(IsActive(allergy),"A No to a question of its own, as before.");
		}

		private string GetLogTexts() {
			return string.Join("\r\n\r\n",DataCore.GetTable("SELECT LogText FROM securitylog WHERE PatNum="+_patNum).Select().Select(x => x[0].ToString()));
		}

		///<summary>Staff untick all that a None would stop: the form and the chart contradict each other, and one of them is wrong. Marking the form says so, begins at No, and the Audit Trail has what staff decided.</summary>
		[TestMethod]
		public void EForm_NoneThatStaffDontFollow_IsMarkedOnlyWithADecision() {
			(string nameLatex,string namePenicillin)=(Unique("Latex"),Unique("Penicillin"));
			Allergy[] arrayAllergies={ NewAllergy(nameLatex),NewAllergy(namePenicillin) };
			EForm eForm=NewEForm(Field("allergiesNone","X"));
			void Untick(FormSheetImport form,GridOD grid) {
				Click(form,grid,x => x.Cells[1].Text==nameLatex);
				Click(form,grid,x => x.Cells[1].Text==namePenicillin);
			}
			string said=PressImport(eForm,action:Untick).Single();
			StringAssert.Contains(said,"The form says that the patient has no allergies, but the chart keeps: "+nameLatex+", "+namePenicillin+".\r\n\r\nIs the form wrong?");
			Assert.IsFalse(said.Contains(MARK),"One question.");
			Assert.AreEqual(0,CountImports());
			Assert.IsFalse(GetLogTexts().Contains("the chart keeps"));
			PressImport(eForm,isGoingOn:true,action:Untick);
			Assert.AreEqual(1,CountImports());
			StringAssert.Contains(GetLogTexts(),"The form says no allergies; the chart keeps: "+nameLatex+", "+namePenicillin+".");
			Assert.IsTrue(arrayAllergies.All(x => IsActive(x)));
		}

		///<summary>By itself: the practice's own Yes goes in; what is unclear does not, and is said after the save and in the Audit Trail.</summary>
		[TestMethod]
		public void EForm_ByItself_AddsTheClearYes_AndNamesTheUnclearAnswer() {
			(string allergyYes,string allergyUnclear,string problemUnclear)=(Unique("Pollen"),Unique("Latex"),Unique("Asthma"));
			GetAllergyDefNum(allergyYes);
			GetAllergyDefNum(allergyUnclear);
			GetDiseaseDefNum(problemUnclear);
			EForm eForm=NewEForm(Radio("allergy:"+allergyYes,"Yes|No","1|0","1"),Radio("allergy:"+allergyUnclear,"Ja|Nein","","Ja"),Radio("problem:"+problemUnclear,"No|Yes","Y|N","Y"));
			eForm.ListEFormFields.ForEach(x => x.AutoImport=true);
			EFormImport.ImportAutoFields(eForm,out List<string> listNotImported);
			Assert.IsTrue(HasAllergy(allergyYes) && !HasAllergy(allergyUnclear) && !HasProblem(problemUnclear));
			string[] arrayLines={ "Allergy not imported, to be decided: "+allergyUnclear+" (the form says: Ja)","Problem not imported, to be decided: "+problemUnclear+" (the form says: No, stored as Y)" };
			CollectionAssert.AreEqual(arrayLines,listNotImported);
			StringAssert.Contains(DataCore.GetTable("SELECT LogText FROM securitylog WHERE PatNum="+_patNum+" AND PermType="+(int)EnumPermType.EFormImport).Rows[0][0].ToString(),arrayLines[0]);
		}
	}
}
