// What a form's import stops: the very allergy, medication or problem the patient left out or answered No, and nothing else (docs/specs/api-chart-clinical.md, section 9, bugs 106 to 115). The
// import window for sheets and eForms, directly and as the request for the OpenPMS API, the eForm imported by itself, and the lists reconciled with a received summary. The windows are built in
// memory and never shown, on a scratch database. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Windows.Forms;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Newtonsoft.Json;
using OpenPmsDental;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalTests;
using UnitTestsCore;

namespace BPROCTests {
	[TestClass]
	public partial class FormImportStopsDbTests {
		private const BindingFlags MEMBER=BindingFlags.Instance|BindingFlags.Static|BindingFlags.NonPublic|BindingFlags.Public;
		private long _patNum;

		[TestInitialize]
		public void TestInitialize() {
			ProcDb.Begin();
			_patNum=PatientT.CreatePatient(suffix:"Stops",lName:"Sample",fName:"Jane").PatNum;
			GetAllergyDefNum("Other");//the practice's lists have it; no import makes one
			GetDiseaseDefNum("Other");
		}

		#region Tools
		private static string Unique(string name) {
			return name+" "+Guid.NewGuid().ToString("N").Substring(0,8);
		}

		private MedicationPat NewMed(string name,string note="",Medication? medication=null,long rxCui=0) {
			MedicationPat medicationPat=new MedicationPat { PatNum=_patNum,MedicationNum=medication?.MedicationNum??0,MedDescript=medication==null ? name : "",PatNote=note,RxCui=rxCui };
			MedicationPats.Insert(medicationPat);
			return medicationPat;
		}

		private static long GetAllergyDefNum(string name) {
			return (AllergyDefs.GetForName(name)??AllergyDefT.CreateAllergyDef(name)).AllergyDefNum;
		}

		private Allergy NewAllergy(string name,string reaction="",bool isActive=true) {
			Allergy allergy=new Allergy { PatNum=_patNum,AllergyDefNum=GetAllergyDefNum(name),Reaction=reaction,StatusIsActive=isActive };
			Allergies.Insert(allergy);
			return allergy;
		}

		private static long GetDiseaseDefNum(string name) {
			DiseaseDefs.RefreshCache();
			DiseaseDef diseaseDef=DiseaseDefs.GetForName(name);
			if(diseaseDef==null) {
				diseaseDef=new DiseaseDef { DiseaseName=name,ICD9Code="",Icd10Code="",SnomedCode="" };
				DiseaseDefs.Insert(diseaseDef);
				DiseaseDefs.RefreshCache();
			}
			return diseaseDef.DiseaseDefNum;
		}

		private Disease NewProblem(string name,string note="",bool isActive=true) {
			Disease disease=new Disease { PatNum=_patNum,DiseaseDefNum=GetDiseaseDefNum(name),PatNote=note,ProbStatus=isActive ? ProblemStatus.Active : ProblemStatus.Inactive };
			Diseases.Insert(disease);
			return disease;
		}

		private static EFormField Field(string dbLink,string value,EnumEFormFieldType enumEFormFieldType=EnumEFormFieldType.CheckBox) {
			return new EFormField { FieldType=enumEFormFieldType,DbLink=dbLink,ValueString=value,ValueLabel="" };
		}

		private static EFormField Typed(string dbLink,string value) {
			return Field(dbLink,value,EnumEFormFieldType.TextField);
		}

		private EForm NewEForm(params EFormField[] arrayFields) {
			return new EForm { PatNum=_patNum,Description="Synthetic",DateTimeShown=DateTime.Now.AddMinutes(1),ListEFormFields=arrayFields.ToList() };
		}

		///<summary>An earlier form of the patient, with these words: then they are no note of the staff (PatientsOwnWords).</summary>
		private void SayOnAForm(params string[] arrayProblems) {
			EForm eForm=NewEForm(Typed("problemsOther",string.Join(", ",arrayProblems)));
			eForm.Status=EnumEFormStatus.Filled;
			eForm.EFormNum=EForms.Insert(eForm);
			eForm.ListEFormFields[0].EFormNum=eForm.EFormNum;
			eForm.ListEFormFields[0].PatNum=_patNum;
			EFormFields.Insert(eForm.ListEFormFields[0]);
		}

		///<summary>The staff's own note at a problem under "Other" was filled into the patient's next form. Now it is not; and what the patient was not shown, they did not take off.</summary>
		[TestMethod]
		public void EForm_AStaffNoteUnderOther_IsNotShownToThePatient_AndIsNotSaidToBeRemoved() {
			SayOnAForm("Vertigo");
			Disease diseasePatient=NewProblem("Other","Vertigo");
			Disease diseaseStaff=NewProblem("Other","Internal remark");
			EForm eForm=NewEForm(Typed("problemsOther",""));
			EFormFiller.FillFields(eForm);
			Assert.AreEqual("Vertigo",eForm.ListEFormFields[0].ValueString);
			eForm.ListEFormFields[0].ValueString="";
			Import(eForm,action:(form,grid) => {
				Assert.AreEqual("Other - Vertigo | (removed) | (tick to mark inactive) | ",GetRow(grid,"Other - Vertigo"));
				Assert.AreEqual("Other - Internal remark | (not on the form) | (tick to mark inactive) | ",GetRow(grid,"Other - Internal remark"));
			},isImported:false);
			eForm.ListEFormFields[0].AutoImport=true;
			EFormImport.ImportAutoFields(eForm,out List<string> listNotImported);
			StringAssert.Contains(string.Join("|",listNotImported),"(the patient removed them from the form): Vertigo");
			Assert.IsFalse(string.Join("|",listNotImported).Contains("Internal"),string.Join("|",listNotImported));
			Assert.IsTrue(IsActive(diseasePatient) && IsActive(diseaseStaff));
		}

		private EForm NewMedForm(EFormMedListLayout? eFormMedListLayout,params (string name,string strength)[] arrayMeds) {
			return NewEForm(new EFormField { FieldType=EnumEFormFieldType.MedicationList,DbLink="",ValueLabel=JsonConvert.SerializeObject(eFormMedListLayout??new EFormMedListLayout()),
				ValueString=JsonConvert.SerializeObject(arrayMeds.Select(x => new EFormMed { MedName=x.name,StrengthFreq=x.strength }).ToList()) });
		}

		private static SheetField Box(string fieldName,string answer,bool isChecked=true) {
			return new SheetField { FieldType=SheetFieldType.CheckBox,FieldName=fieldName,FieldValue=isChecked ? "X" : "",RadioButtonValue=answer };
		}

		private Sheet NewSheet(params SheetField[] arrayFields) {
			for(int i=0;i<arrayFields.Length;i++) {
				arrayFields[i].SheetFieldNum=i+1;
			}
			return new Sheet { SheetType=SheetTypeEnum.MedicalHistory,PatNum=_patNum,DateTimeSheet=DateTime.Now,Description="Synthetic history",SheetFields=arrayFields.ToList(),
				Parameters=new List<SheetParameter> { new SheetParameter(true,"PatNum") { ParamValue=_patNum } } };
		}

		///<summary>Opens the import window, lets the test look at it or click in it, and imports; whether a None is meant, or the form is wrong, is answered Yes. Returns what the window would have sent to the API: "Stop 5", "Add Latex", in its order.</summary>
		private static List<string> Import(EForm? eForm,Sheet? sheet=null,Action<FormSheetImport,GridOD>? action=null,bool isImported=true) {
			List<string> listRequest=new List<string>();
			WindowRig.Run(() => {
				using FormSheetImport formSheetImport=new FormSheetImport { EFormCur=eForm,SheetCur=sheet };
				Assert.AreNotEqual(IntPtr.Zero,formSheetImport.Handle);
				WindowRig.Call(formSheetImport,"FormSheetImport_Load");
				action?.Invoke(formSheetImport,WindowRig.Get<GridOD>(formSheetImport,"gridMain"));
				ImportHealthHistoryRequest request=(ImportHealthHistoryRequest)typeof(FormSheetImport).GetMethod("MakeHealthRequest",MEMBER)!.Invoke(formSheetImport,null)!;
				listRequest.AddRange(request.Allergies!.Select(x => x.Do+" "+(x.Name??x.AllergyNum.ToString())));
				listRequest.AddRange(request.Medications!.Select(x => x.Do+" "+(x.Name??x.MedicationPatNum.ToString())));
				listRequest.AddRange(request.Problems!.Select(x => x.Do+" "+(x.Name??x.DiseaseNum.ToString())));
				if(isImported) {
					WindowRig.Call(formSheetImport,"butImport_Click");
				}
			},form => TryAnswer(form,"Make these inactive:",isYes:true,out bool _) || TryAnswer(form,"Is the form wrong?",isYes:true,out bool _));
			DiseaseDefs.RefreshCache();
			return listRequest;
		}

		///<summary>The row the window shows for one of the patient's: "current | entered | import | ticked".</summary>
		private static string GetRow(GridOD gridOD,string current,int index=0) {
			GridRow gridRow=gridOD.ListGridRows.Where(x => x.Cells[1].Text==current).ElementAt(index);
			return string.Join(" | ",gridRow.Cells.Skip(1).Take(4).Select(x => x.Text));
		}

		private static void Click(FormSheetImport formSheetImport,GridOD gridOD,Func<GridRow,bool> funcIsRow) {
			WindowRig.CallWith(formSheetImport,"gridMain_CellClick",new ODGridClickEventArgs(4,gridOD.ListGridRows.ToList().FindIndex(x => funcIsRow(x)),MouseButtons.Left));
		}

		private static void Answer(FormSheetImport formSheetImport,GridOD gridOD,Func<GridRow,bool> funcIsRow,YN answer) {
			IList listImportRows=(IList)typeof(FormSheetImport).GetField("_listImportRows",MEMBER)!.GetValue(formSheetImport)!;
			typeof(FormSheetImport).GetMethod("AnswerEFormHealthRow",MEMBER)!.Invoke(formSheetImport,
				new[] { listImportRows[gridOD.ListGridRows.ToList().FindIndex(x => funcIsRow(x))],answer });
		}

		private bool IsTaken(MedicationPat medicationPat) {
			return MedicationPats.IsMedActive(MedicationPats.GetOne(medicationPat.MedicationPatNum));
		}

		private bool IsActive(Allergy allergy) {
			return Allergies.GetAll(_patNum,true).Single(x => x.AllergyNum==allergy.AllergyNum).StatusIsActive;
		}

		private bool IsActive(Disease disease) {
			return Diseases.Refresh(_patNum,showActiveOnly:false).Single(x => x.DiseaseNum==disease.DiseaseNum).ProbStatus==ProblemStatus.Active;
		}

		private List<string> ImportByItself(params EFormField[] arrayFields) {
			List<string> listNotImported=new List<string>();
			EForm eForm=NewEForm(arrayFields);
			object request=typeof(EFormImport).GetMethod("MakeHealthRequest",MEMBER)!.Invoke(null,new object?[] { eForm,arrayFields.ToList(),_patNum,listNotImported,null,null })!;
			foreach(string method in new[] { "ImportAllergies","ImportProblems" }) {
				typeof(EFormImport).GetMethod(method,MEMBER)!.Invoke(null,new object[] { request,_patNum });
			}
			return listNotImported;
		}
		#endregion Tools

		#region Names that the practice's list lacks
		///<summary>A box, a typed name and a sheet's Yes: they go in as Other in the patient's words, and into the practice's list only where staff tick that.</summary>
		[TestMethod]
		[DataRow(true)]
		[DataRow(false)]
		public void ANameThatTheListLacks_GoesInAsOther_UnlessItIsTickedForTheList(bool isEForm) {
			GetAllergyDefNum("Other");
			GetDiseaseDefNum("Other");
			string allergy=Unique("Kiwi");
			string allergyForList=Unique("Mango");
			string problem=Unique("Gout");
			EForm eForm=NewEForm(Field("allergy:"+allergy,"X"),Field("allergy:"+allergyForList,"X"),Field("problem:"+problem,"X"));
			Sheet sheet=NewSheet(Box("allergy:"+allergy,"Y"),Box("allergy:"+allergyForList,"Y"),Box("problem:"+problem,"Y"));
			Import(isEForm ? eForm : null,isEForm ? null : sheet,(form,grid) => {
				Assert.AreEqual("Add to List",grid.Columns[5].Heading);
				GridRow GetRowOf(string name) => grid.ListGridRows.Single(x => x.Cells[isEForm ? 2 : 0].Text==name);
				Assert.AreEqual(isEForm ? "(add as Other)" : "Y (as Other)",GetRowOf(allergy).Cells[3].Text);
				Assert.IsTrue(new[] { allergy,allergyForList,problem }.All(x => GetRowOf(x).Cells[5].Text==""),"It starts empty.");
				WindowRig.CallWith(form,"gridMain_CellClick",new ODGridClickEventArgs(5,grid.ListGridRows.IndexOf(GetRowOf(allergyForList)),MouseButtons.Left));
				Assert.AreEqual((isEForm ? "(add)" : "Y","X"),(GetRowOf(allergyForList).Cells[3].Text,GetRowOf(allergyForList).Cells[5].Text));
			});
			Assert.AreEqual((true,false,true),(AllergyDefs.GetForName(allergy)==null,AllergyDefs.GetForName(allergyForList)==null,DiseaseDefs.GetForName(problem)==null));
			CollectionAssert.AreEquivalent(new[] { "Other "+allergy,allergyForList+" " },Allergies.GetAll(_patNum,false).Select(x => AllergyDefs.GetDescription(x.AllergyDefNum)+" "+x.Reaction).ToList());
			Assert.AreEqual("Other "+problem,Diseases.Refresh(_patNum,showActiveOnly:true).Select(x => DiseaseDefs.GetName(x.DiseaseDefNum)+" "+x.PatNote).Single());
			Import(isEForm ? eForm : null,isEForm ? null : sheet);
			Assert.AreEqual((2,1),(Allergies.GetAll(_patNum,false).Count,Diseases.Refresh(_patNum,showActiveOnly:true).Count),"The same form again adds nothing twice.");
		}

		///<summary>Where the practice doesn't want unlisted names as Other, none is ticked, and Import asks about those that are left out. A tick in either column takes one over.</summary>
		[TestMethod]
		[DataRow("box")]
		[DataRow("typed")]
		[DataRow("sheet")]
		public void WhereOtherIsNotWanted_NothingIsTicked_AndImportAsks(string form) {
			string allergy=Unique("Kiwi");
			string problem=Unique("Gout");
			EForm? eForm=form=="box" ? NewEForm(Field("allergy:"+allergy,"X"),Field("problem:"+problem,"X")) : form=="typed" ? NewEForm(Typed("allergiesOther",allergy),Typed("problemsOther",problem)) : null;
			Sheet? sheet=form=="sheet" ? NewSheet(Box("allergy:"+allergy,"Y"),Box("problem:"+problem,"Y")) : null;
			EFormImport.SetAllergiesAsOther(false);
			try {
				List<string> listRequest=Import(eForm,sheet,(formSheetImport,grid) => {
					int IndexOf(string name) => grid.ListGridRows.ToList().FindIndex(x => x.Cells[form=="sheet" ? 0 : 2].Text==name);
					string GetLeftOut() => string.Join(",",(List<string>)typeof(FormSheetImport).GetMethod("GetNamesLeftOut",MEMBER)!.Invoke(formSheetImport,null)!);
					Assert.AreEqual(("","X"),(grid.ListGridRows[IndexOf(allergy)].Cells[4].Text,grid.ListGridRows[IndexOf(problem)].Cells[4].Text),"The setting is for allergies and for problems.");
					Assert.AreEqual(allergy,GetLeftOut());
					WindowRig.CallWith(formSheetImport,"gridMain_CellClick",new ODGridClickEventArgs(4,IndexOf(allergy),MouseButtons.Left));
					Assert.AreEqual("",GetLeftOut());
					WindowRig.CallWith(formSheetImport,"gridMain_CellClick",new ODGridClickEventArgs(4,IndexOf(allergy),MouseButtons.Left));
					Assert.AreEqual(allergy,GetLeftOut());
					WindowRig.CallWith(formSheetImport,"gridMain_CellClick",new ODGridClickEventArgs(5,IndexOf(allergy),MouseButtons.Left));
					Assert.AreEqual(("X",""),(grid.ListGridRows[IndexOf(allergy)].Cells[4].Text,GetLeftOut()));
				},isImported:false);
				CollectionAssert.AreEquivalent(new[] { "Add "+allergy,"Add "+problem },listRequest);
			}
			finally {
				EFormImport.SetAllergiesAsOther(true);
			}
		}

		[TestMethod]
		public void WithoutOtherInTheList_ImportSaysSo_AndTheTickIsTheWay() {
			DataCore.NonQ("UPDATE allergydef SET Description='Not Other' WHERE Description='Other'");
			try {
				string allergy=Unique("Kiwi");
				WindowRig.Run(() => {
					using FormSheetImport formSheetImport=new FormSheetImport { EFormCur=NewEForm(Field("allergy:"+allergy,"X")) };
					Assert.AreNotEqual(IntPtr.Zero,formSheetImport.Handle);
					WindowRig.Call(formSheetImport,"FormSheetImport_Load");
					bool IsOtherInLists(out string told) {
						string text="";
						SetupListsL.ActionShowOverride=x => text=x;
						try {
							bool isThere=(bool)typeof(FormSheetImport).GetMethod("IsOtherInLists",MEMBER)!.Invoke(formSheetImport,null)!;
							told=text;
							return isThere;
						}
						finally {
							SetupListsL.ActionShowOverride=null;
						}
					}
					Assert.IsFalse(IsOtherInLists(out string toldFirst));
					StringAssert.Contains(toldFirst,allergy);
					GridOD gridOD=WindowRig.Get<GridOD>(formSheetImport,"gridMain");
					WindowRig.CallWith(formSheetImport,"gridMain_CellClick",new ODGridClickEventArgs(5,gridOD.ListGridRows.ToList().FindIndex(x => x.Cells[2].Text==allergy),MouseButtons.Left));
					Assert.IsTrue(IsOtherInLists(out string _));
				});
				Assert.IsNull(AllergyDefs.GetForName("Other"),"None is made.");
			}
			finally {
				DataCore.NonQ("UPDATE allergydef SET Description='Other' WHERE Description='Not Other'");
			}
		}

		///<summary>The same six cases as the OpenPMS API's other clients (Window in tests/EFormTests/Data/eform-gap-cases.json), for a box and a typed name of an eForm and for a medical history sheet, allergies and problems:
		///what is sent, what is only said, and what becomes of an entry that is in the chart as Other.</summary>
		[TestMethod]
		public void TheWindowsCases() {
			GetAllergyDefNum("Other");
			GetDiseaseDefNum("Other");
			using System.Text.Json.JsonDocument jsonDocument=System.Text.Json.JsonDocument.Parse(File.ReadAllText(FindRepoFile(Path.Combine("tests","EFormTests","Data","eform-gap-cases.json"))));
			int count=0;
			foreach(System.Text.Json.JsonElement jsonElement in jsonDocument.RootElement.GetProperty("Window").EnumerateArray()) {
				foreach(bool isProblem in new[] { false,true }) {
					foreach(string form in new[] { "box","typed","sheet" }) {
						count++;
						string what=jsonElement.GetProperty("Name").GetString()+" "+form+" "+(isProblem ? "problem" : "allergy");
						TestInitialize();//another patient
						string name=Unique(jsonElement.GetProperty("Form").GetString()!);
						bool isTicked=jsonElement.GetProperty("Ticked").GetBoolean();
						bool isOtherInChart=jsonElement.GetProperty("Chart").GetArrayLength()>0;
						Allergy? allergy=!isProblem && isOtherInChart ? NewAllergy("Other",name) : null;
						Disease? disease=isProblem && isOtherInChart ? NewProblem("Other",name) : null;
						List<System.Text.Json.JsonElement> listSends=jsonElement.GetProperty("Sends").EnumerateArray().ToList();
						string expected=string.Join(",",listSends.Where(x => x.GetProperty("Operation").GetString()=="importHealthHistory").Select(x => x.GetProperty("Item")).Select(x => x.GetProperty("Do").GetString()+" "+name+" "
							+x.GetProperty("Unlisted").GetString()));
						bool isMadeInList=listSends.Any(x => x.GetProperty("Operation").GetString()=="createAllergyDef");
						string link=(isProblem ? "problem:" : "allergy:")+name;
						EForm? eForm=form=="box" ? NewEForm(Field(link,"X")) : form=="typed" ? NewEForm(Typed(isProblem ? "problemsOther" : "allergiesOther",name)) : null;
						bool hasOther=jsonElement.GetProperty("HasOther").GetBoolean();
						void RenameOther(string from,string to) {
							DataCore.NonQ("UPDATE allergydef SET Description='"+to+"' WHERE Description='"+from+"'");
							DataCore.NonQ("UPDATE diseasedef SET DiseaseName='"+to+"' WHERE DiseaseName='"+from+"'");
							DiseaseDefs.RefreshCache();
						}
						if(!hasOther) {
							RenameOther("Other","Not Other");
						}
						string told="";
						SetupListsL.ActionShowOverride=x => told+=x;
						try {
							WindowRig.Run(() => {
								using FormSheetImport formSheetImport=new FormSheetImport { EFormCur=eForm,SheetCur=eForm==null ? NewSheet(Box(link,"Y")) : null };
								Assert.AreNotEqual(IntPtr.Zero,formSheetImport.Handle);
								WindowRig.Call(formSheetImport,"FormSheetImport_Load");
								GridOD gridOD=WindowRig.Get<GridOD>(formSheetImport,"gridMain");
								int index=gridOD.ListGridRows.ToList().FindIndex(x => x.Cells.Take(3).Any(y => y.Text.Contains(name)));
								Assert.AreEqual("",gridOD.ListGridRows[index].Cells[5].Text,what+": the tick starts empty.");
								if(isTicked) {
									WindowRig.CallWith(formSheetImport,"gridMain_CellClick",new ODGridClickEventArgs(5,index,MouseButtons.Left));
								}
								object? CallWindow(string method) => typeof(FormSheetImport).GetMethod(method,MEMBER)!.Invoke(formSheetImport,null);
								bool isSaid=jsonElement.TryGetProperty("IsSaid",out System.Text.Json.JsonElement isSaidValue) && isSaidValue.GetBoolean();
								Assert.AreEqual(!isSaid,(bool)CallWindow("IsOtherInLists")!,what);
								Assert.AreEqual(isSaid,told.Contains(name),what+": "+told);
								if(isSaid) {
									return;//Import ends here
								}
								Assert.IsTrue((bool)CallWindow("PutOthersInList")!,what);
								ImportHealthHistoryRequest request=(ImportHealthHistoryRequest)CallWindow("MakeHealthRequest")!;
								Assert.AreEqual(expected,string.Join(",",isProblem ? request.Problems!.Select(x => x.Do+" "+x.Name+" "+x.Unlisted) : request.Allergies!.Select(x => x.Do+" "+x.Name+" "+x.Unlisted)),what);
							});
						}
						finally {
							SetupListsL.ActionShowOverride=null;
							if(!hasOther) {
								RenameOther("Not Other","Other");
							}
						}
						DiseaseDefs.RefreshCache();
						Assert.AreEqual(isMadeInList,isProblem ? DiseaseDefs.GetForName(name)!=null : AllergyDefs.GetForName(name)!=null,what);
						if(allergy!=null) {
							Allergy allergyNow=Allergies.GetAll(_patNum,true).Single();
							Assert.AreEqual((allergy.AllergyNum,isMadeInList ? name : "Other",isMadeInList ? "" : name),(allergyNow.AllergyNum,AllergyDefs.GetDescription(allergyNow.AllergyDefNum),allergyNow.Reaction),what);
						}
						if(disease!=null) {
							Disease diseaseNow=Diseases.Refresh(_patNum,showActiveOnly:false).Single();
							Assert.AreEqual((disease.DiseaseNum,isMadeInList ? name : "Other",isMadeInList ? "" : name),(diseaseNow.DiseaseNum,DiseaseDefs.GetName(diseaseNow.DiseaseDefNum),diseaseNow.PatNote),what);
						}
					}
				}
			}
			Assert.AreEqual(6*6,count,"The table was read.");
		}

		private static string FindRepoFile(string path) {
			DirectoryInfo? directoryInfo=new DirectoryInfo(AppContext.BaseDirectory);
			while(directoryInfo!=null && !File.Exists(Path.Combine(directoryInfo.FullName,path))) {
				directoryInfo=directoryInfo.Parent;
			}
			return Path.Combine(directoryInfo!.FullName,path);
		}
		#endregion Names that the practice's list lacks

		#region A part of an address
		///<summary>A new street beside the chart's old city: a warning stands above the address as long as it is so. It is about what would go into the chart, not about what the form has.</summary>
		[TestMethod]
		[DataRow(true)]
		[DataRow(false)]
		public void ANewStreetBesideTheOldCity_IsPointedOut(bool isEForm) {
			DataCore.NonQ("UPDATE patient SET Address='1 Old Street',City='Oldtown',State='CA',Zip='90001' WHERE PatNum="+_patNum);
			SheetField Input(string fieldName,string value) => new SheetField { FieldType=SheetFieldType.InputField,FieldName=fieldName,FieldValue=value };
			Sheet sheet=NewSheet(Input("Address","2 New Street"),Input("City","Newtown"),Input("State","ca"));
			sheet.SheetType=SheetTypeEnum.PatientForm;
			EForm eForm=NewEForm(Typed("Address","2 New Street"),Typed("City","Newtown"),Typed("State","ca"));
			Import(isEForm ? eForm : null,isEForm ? null : sheet,(form,grid) => {
				string GetNote() => string.Join("|",grid.ListGridRows.Select((x,i) => (text:x.Cells[2].Text,next:i+1<grid.ListGridRows.Count ? grid.ListGridRows[i+1].Cells[0].Text : ""))
					.Where(x => x.text.Contains("beside the old")).Select(x => x.text+" > "+x.next));
				Assert.AreEqual("New street beside the old Zip > Address",GetNote(),"The form doesn't have the ZIP.");
				Click(form,grid,x => x.Cells[0].Text=="City");
				Assert.AreEqual("New street beside the old City, Zip > Address",GetNote());
				Click(form,grid,x => x.Cells[0].Text=="Address");
				Assert.AreEqual("",GetNote(),"The old address stays as it is.");
			},isImported:false);
		}

		[TestMethod]
		public void WhichOldPartsStay() {
			string GetOldParts(params (string name,string chart,string? import,bool isTicked)[] arrayFields) => string.Join(",",
				FormImportMix.GetOldParts(arrayFields.Select(x => new FormImportMixField { Name=x.name,Chart=x.chart,Import=x.import,IsTicked=x.isTicked }).ToList()));
			Assert.AreEqual("City",GetOldParts(("Address","1 Old","2 New",true),("City","Oldtown",null,false)));
			Assert.AreEqual("City",GetOldParts(("Address","","2 New",true),("City","Oldtown","Newtown",false)),"The chart has a city alone.");
			Assert.AreEqual("",GetOldParts(("Address","1 Old","2 New",true),("City","Oldtown","oldtown ",false)),"The form says the same.");
			Assert.AreEqual("",GetOldParts(("Address","1 Old","2 New",true),("City","Oldtown","Newtown",true),("Zip","",null,false)));
			Assert.AreEqual("",GetOldParts(("Address","1 Old","1 OLD",true),("City","Oldtown",null,false)),"No new street.");
			Assert.AreEqual("",GetOldParts(("Address","1 Old","2 New",false),("City","Oldtown",null,false)));
			Assert.AreEqual("ICEPhone",GetOldParts(("ICEName","Ann","Ben",true),("ICEPhone","(555) 555-0100",null,false)));
			Assert.AreEqual("",GetOldParts(("ICEName","Ann","",true),("ICEPhone","(555) 555-0100",null,false)),"The name is only taken away.");
		}
		#endregion A part of an address

		#region Medications of an eForm (bugs 106, 107, 108)
		///<summary>Two that came as text (eRx, an eForm) have no number in the list of medications: the one left out is stopped, not the first.</summary>
		[TestMethod]
		public void EForm_AMedicationLeftOut_IsTheOneThatIsStopped() {
			MedicationPat medicationPatA=NewMed(Unique("Text A"));
			MedicationPat medicationPatB=NewMed(Unique("Text B"));
			List<string> listRequest=Import(NewMedForm(null,(medicationPatA.MedDescript,"")));
			Assert.IsTrue(IsTaken(medicationPatA),"The patient named it.");
			Assert.IsFalse(IsTaken(medicationPatB),"The patient left it out.");
			CollectionAssert.AreEqual(new[] { "Stop "+medicationPatB.MedicationPatNum },listRequest);
		}

		///<summary>All left out: all are stopped, also one that the chart has twice.</summary>
		[TestMethod]
		public void EForm_EveryMedicationLeftOut_StopsEachRow() {
			Medication medication=MedicationT.CreateMedication(Unique("Listed twice"));
			Medications.RefreshCache();
			List<MedicationPat> listMedicationPats=new List<MedicationPat> { NewMed(Unique("Text A")),NewMed(Unique("Text B")),NewMed("",medication:medication),NewMed("",medication:medication) };
			List<string> listRequest=Import(NewMedForm(null));
			Assert.AreEqual(0,listMedicationPats.Count(IsTaken));
			CollectionAssert.AreEqual(listMedicationPats.Select(x => "Stop "+x.MedicationPatNum).ToList(),listRequest);
		}

		///<summary>One name twice in the chart, once on the form: neither is stopped by itself; the window shows the other one, for staff to tick.</summary>
		[TestMethod]
		public void EForm_OneNameOfTwoStrengths_NamedOnce_StopsNeither_UntilStaffTickIt() {
			string name=Unique("Ibuprofen");
			MedicationPat medicationPat200=NewMed(name,"200 mg");
			MedicationPat medicationPat600=NewMed(name,"600 mg");
			EForm eForm=NewMedForm(null,(name,"600 mg"));
			List<string> listRequest=Import(eForm,action:(form,grid) => {
				Assert.AreEqual(name+" (200 mg) | (same name on the form) | (tick to mark inactive) | ",GetRow(grid,name+" (200 mg)"));
				Assert.AreEqual(name+" (600 mg) | "+name+" (600 mg) |  | ",GetRow(grid,name+" (600 mg)"));
			},isImported:false);
			Assert.AreEqual(0,listRequest.Count);
			Import(eForm,action:(form,grid) => {
				Click(form,grid,x => x.Cells[1].Text==name+" (200 mg)");
				Assert.AreEqual(name+" (200 mg) | (same name on the form) | (mark inactive) | X",GetRow(grid,name+" (200 mg)"));
			});
			Assert.IsFalse(IsTaken(medicationPat200));
			Assert.IsTrue(IsTaken(medicationPat600));
		}

		///<summary>The strengths of two of one name went to the first of them, the last one over the first.</summary>
		[TestMethod]
		public void EForm_TwoOfOneName_EachKeepsItsStrength() {
			string name=Unique("Ibuprofen");
			MedicationPat medicationPat200=NewMed(name,"200 mg");
			MedicationPat medicationPat600=NewMed(name,"600 mg");
			Import(NewMedForm(new EFormMedListLayout { ImportCol2Overwrite=true },(name,"400 mg"),(name,"600 mg")));
			Assert.AreEqual("400 mg",MedicationPats.GetOne(medicationPat200.MedicationPatNum).PatNote);
			Assert.AreEqual("600 mg",MedicationPats.GetOne(medicationPat600.MedicationPatNum).PatNote);
		}

		///<summary>Two strengths typed for one medication: neither is lost, for one the patient has and for a new one, which is still added once.</summary>
		[TestMethod]
		[DataRow(true)]
		[DataRow(false)]
		public void EForm_OneMedicationTypedWithTwoStrengths_KeepsBoth(bool isInChart) {
			string name=Unique("Ibuprofen");
			if(isInChart) {
				NewMed(name,"as needed");
			}
			Import(NewMedForm(new EFormMedListLayout { ImportCol2Append=true },(name,"200 mg"),(name.ToUpper(),"600 mg"),(name,"200 mg")));
			Assert.AreEqual((isInChart ? "as needed\r\n" : "")+"200 mg\r\n600 mg",MedicationPats.Refresh(_patNum,true).Single().PatNote);
		}

		[TestMethod]
		public void EForm_StrengthAndFrequency_AreImportedAsTheFormSays() {
			string date=DateTime.Today.ToShortDateString()+"-";
			foreach((EFormMedListLayout layout,string expected) in new[] { (new EFormMedListLayout(),"old"),(new EFormMedListLayout { ImportCol2Overwrite=true },"new"),
				(new EFormMedListLayout { ImportCol2OverwriteDate=true },date+"new"),(new EFormMedListLayout { ImportCol2Append=true },"old\r\nnew"),
				(new EFormMedListLayout { ImportCol2AppendDate=true },"old\r\n"+date+"new"),(new EFormMedListLayout { ImportCol1=false,ImportCol2Overwrite=true },"old") })
			{
				MedicationPat medicationPat=NewMed(Unique("Strength"),"old");
				Import(NewMedForm(layout,MedicationPats.Refresh(_patNum,false).Select(x => (x.MedDescript,x.MedicationPatNum!=medicationPat.MedicationPatNum ? "" : "new")).ToArray()));
				Assert.AreEqual(expected,MedicationPats.GetOne(medicationPat.MedicationPatNum).PatNote);
			}
		}

		///<summary>Column 1 is not imported, so nothing is added; then nothing is stopped either, unless staff tick it.</summary>
		[TestMethod]
		public void EForm_NamesAreNotImported_StopsNothing() {
			MedicationPat medicationPat=NewMed(Unique("Kept"));
			Import(NewMedForm(new EFormMedListLayout { ImportCol1=false },(Unique("Spelled differently"),"")),
				action:(form,grid) => Assert.AreEqual(medicationPat.MedDescript+" | (removed) | (tick to mark inactive) | ",GetRow(grid,medicationPat.MedDescript)));
			Assert.IsTrue(IsTaken(medicationPat));
		}

		///<summary>A list that nobody filled in says nothing; None is a list without a medication.</summary>
		[TestMethod]
		public void EForm_AListNeverFilledIn_StopsNothing() {
			MedicationPat medicationPat=NewMed(Unique("Kept"));
			EForm eForm=NewMedForm(null);
			eForm.ListEFormFields[0].ValueString="";
			CollectionAssert.AreEqual(Array.Empty<string>(),Import(eForm,isImported:false));
			CollectionAssert.AreEqual(new[] { "Stop "+medicationPat.MedicationPatNum },Import(NewMedForm(null),isImported:false));
		}

		///<summary>Another spelling is another name: the window shows the one that is stopped and the one that is added, each with its own tick.</summary>
		[TestMethod]
		public void EForm_AMedicationSpelledDifferently_IsShownAsStoppedAndAdded_AndStaffCanKeepIt() {
			MedicationPat medicationPat=NewMed(Unique("Lisinopril"));
			string spelled=Unique("Lisinoprill");
			Import(NewMedForm(null,(spelled,"")),action:(form,grid) => {
				Assert.AreEqual(medicationPat.MedDescript+" | (removed) | (mark inactive) | X",GetRow(grid,medicationPat.MedDescript));
				Assert.IsTrue(grid.ListGridRows.Any(x => x.Cells[2].Text==spelled && x.Cells[3].Text=="(add)" && x.Cells[4].Text=="X"));
				Click(form,grid,x => x.Cells[1].Text==medicationPat.MedDescript);
			});
			Assert.IsTrue(IsTaken(medicationPat));
			Assert.AreEqual(2,MedicationPats.Refresh(_patNum,false).Count);
		}

		///<summary>Bug 109: Yes on a row that the import would stop stopped it all the same, and No on a row that it would add added it.</summary>
		[TestMethod]
		public void EForm_StaffsOwnAnswer_IsWhatIsDone() {
			MedicationPat medicationPatKept=NewMed(Unique("Kept"));
			MedicationPat medicationPatStopped=NewMed(Unique("Stopped"));
			string added=Unique("Not added");
			Import(NewMedForm(null,(medicationPatStopped.MedDescript,""),(added,""),(Unique("Added"),"")),action:(form,grid) => {
				Answer(form,grid,x => x.Cells[1].Text==medicationPatKept.MedDescript,YN.Yes);
				Answer(form,grid,x => x.Cells[1].Text==medicationPatStopped.MedDescript,YN.No);
				Answer(form,grid,x => x.Cells[2].Text==added,YN.No);
			});
			Assert.IsTrue(IsTaken(medicationPatKept));
			Assert.IsFalse(IsTaken(medicationPatStopped));
			Assert.IsFalse(MedicationPats.Refresh(_patNum,true).Exists(x => x.MedDescript==added));
			Assert.AreEqual(3,MedicationPats.Refresh(_patNum,true).Count);
		}
		#endregion Medications of an eForm (bugs 106, 107, 108)

		#region Allergies and problems of an eForm (bugs 106, 110, 111, 113)
		///<summary>No to a box stops each row of that name in the window. When the form is imported by itself nothing is stopped.</summary>
		[TestMethod]
		[DataRow(true)]
		[DataRow(false)]
		public void EForm_ANoToWhatIsInTheChartTwice_StopsBothInTheWindow(bool isWindow) {
			string allergy=Unique("Latex");
			string problem=Unique("Asthma");
			List<Allergy> listAllergies=new List<Allergy> { NewAllergy(allergy,"Rash"),NewAllergy(allergy),NewAllergy(Unique("Another")) };
			List<Disease> listDiseases=new List<Disease> { NewProblem(problem),NewProblem(problem,"Mild"),NewProblem(Unique("Another")) };
			EFormField[] arrayFields=new[] { Field("allergy:"+allergy,""),Field("problem:"+problem,"N",EnumEFormFieldType.RadioButtons) };
			if(isWindow) {
				Import(NewEForm(arrayFields));
			}
			else {
				ImportByItself(arrayFields);
			}
			CollectionAssert.AreEqual(new[] { !isWindow,!isWindow,true },listAllergies.Select(IsActive).ToList());
			CollectionAssert.AreEqual(new[] { !isWindow,!isWindow,true },listDiseases.Select(IsActive).ToList());
		}

		///<summary>No to "Other" of a patient with two of them: nobody can tell which, so neither is stopped, and it is said. The first one was.</summary>
		[TestMethod]
		[DataRow(true)]
		[DataRow(false)]
		public void EForm_ANoToOther_OfSeveral_StopsNone_AndSaysSo(bool isWindow) {
			List<Allergy> listAllergies=new List<Allergy> { NewAllergy("Other","Kiwi"),NewAllergy("Other","Peanut") };
			List<Disease> listDiseases=new List<Disease> { NewProblem("Other","Gout"),NewProblem("Other","Vertigo") };
			EFormField[] arrayFields=new[] { Field("allergy:Other",""),Field("problem:Other","") };
			if(isWindow) {
				Import(NewEForm(arrayFields),action:(form,grid) => {
					Assert.AreEqual("Other - Kiwi | (unchecked) | (tick to mark inactive) | ",GetRow(grid,"Other - Kiwi"));
					Assert.AreEqual("Other - Vertigo | (unchecked) | (tick to mark inactive) | ",GetRow(grid,"Other - Vertigo"));
				},isImported:false);
			}
			else {
				CollectionAssert.AreEqual(new[] { EFormImport.GetAllergiesNotStoppedText(),EFormImport.GetProblemsNotStoppedText() },ImportByItself(arrayFields));
			}
			Assert.IsTrue(listAllergies.All(IsActive));
			Assert.IsTrue(listDiseases.All(IsActive));
		}

		///<summary>The only one is the one that is meant.</summary>
		[TestMethod]
		public void EForm_ANoToOther_OfOne_StopsIt() {
			Allergy allergy=NewAllergy("Other","Kiwi");
			Import(NewEForm(Field("allergy:Other","")));
			Assert.IsFalse(IsActive(allergy));
		}

		///<summary>Several "Other" problems: the one that is no longer typed is listed without a tick, as an allergy is, for staff to stop. One with a comma, or without a text, is never in the box, so
		///nothing is known of it; it was stopped by every form. A form that was filled elsewhere does not say that the patient removed it.</summary>
		[TestMethod]
		[DataRow(false)]
		[DataRow(true)]
		public void EForm_ProblemsTheTypedBoxCannotHold_AreNotStopped(bool isFilledElsewhere) {
			Disease diseaseTyped=NewProblem("Other","Gout ");
			Disease diseaseLeftOut=NewProblem("Other","Vertigo");
			Disease diseaseComma=NewProblem("Other","Hip, replaced");
			Disease diseaseNoText=NewProblem("Other");
			Disease diseaseNameComma=NewProblem(Unique("Diabetes, type 2"));
			SayOnAForm("Gout","Vertigo");
			EForm eForm=NewEForm(Typed("problemsOther",""));
			EFormFiller.FillFields(eForm);
			StringAssert.Contains(eForm.ListEFormFields[0].ValueString,"Vertigo");
			Assert.IsFalse(eForm.ListEFormFields[0].ValueString.Contains("Hip"));
			eForm.ListEFormFields[0].ValueString="gout, ";
			eForm.Status=isFilledElsewhere ? EnumEFormStatus.Filled : EnumEFormStatus.None;
			List<string> listRequest=Import(eForm,action:(form,grid) => {
				Assert.AreEqual("Other - Vertigo | "+(isFilledElsewhere ? "(not on the form)" : "(removed)")+" | (tick to mark inactive) | ",GetRow(grid,"Other - Vertigo"));
				foreach(string current in new[] { "Other - Hip, replaced","Other - ",DiseaseDefs.GetName(diseaseNameComma.DiseaseDefNum) }) {
					Assert.AreEqual(current+" |  |  | ",GetRow(grid,current));
				}
			});
			Assert.AreEqual(0,listRequest.Count);
			Assert.IsTrue(IsActive(diseaseLeftOut));
			CollectionAssert.AreEqual(new[] { "Stop "+diseaseLeftOut.DiseaseNum },Import(eForm,action:(form,grid) => Click(form,grid,x => x.Cells[1].Text=="Other - Vertigo")));
			Assert.IsFalse(IsActive(diseaseLeftOut),"Staff ticked it.");
			Assert.IsTrue(new[] { diseaseTyped,diseaseComma,diseaseNoText,diseaseNameComma }.All(IsActive));
			Assert.AreEqual(5,Diseases.Refresh(_patNum,showActiveOnly:false).Count,"An empty entry adds nothing.");
		}

		///<summary>None still stops all of them: each has its row in the window.</summary>
		[TestMethod]
		public void EForm_None_StopsAll() {
			List<Allergy> listAllergies=new List<Allergy> { NewAllergy("Other","Kiwi"),NewAllergy("Other","Peanut") };
			List<Disease> listDiseases=new List<Disease> { NewProblem("Other","Hip, replaced"),NewProblem("Other","Vertigo") };
			Import(NewEForm(Field("allergiesNone","X"),Field("allergy:Other",""),Field("problemsNone","X"),Typed("problemsOther","")));
			Assert.IsFalse(listAllergies.Exists(IsActive));
			Assert.IsFalse(listDiseases.Exists(IsActive));
		}

		///<summary>Typed in another spelling than its box, which is empty: the patient has it. By itself the form added it and stopped it again; one the patient had was stopped.</summary>
		[TestMethod]
		[DataRow(true,true)]
		[DataRow(true,false)]
		[DataRow(false,true)]
		[DataRow(false,false)]
		public void EForm_WhatThePatientTyped_IsNotStoppedByItsEmptyBox(bool isWindow,bool isInChart) {
			string allergy=Unique("Latex");
			string problem=Unique("Asthma");
			GetAllergyDefNum(allergy);
			GetDiseaseDefNum(problem);
			if(isInChart) {
				NewAllergy(allergy);
				NewProblem(problem);
			}
			EFormField[] arrayFields=new[] { Typed("allergiesOther",allergy.ToLower()),Field("allergy:"+allergy,""),Typed("problemsOther",problem.ToLower()),Field("problem:"+problem,"") };
			if(isWindow) {
				List<string> listRequest=Import(NewEForm(arrayFields),isImported:!isInChart);
				Assert.AreEqual(isInChart ? 0 : 2,listRequest.Count);
			}
			else {
				ImportByItself(arrayFields);
			}
			Assert.IsTrue(Allergies.GetAll(_patNum,true).Single().StatusIsActive);
			Assert.AreEqual(ProblemStatus.Active,Diseases.Refresh(_patNum,showActiveOnly:false).Single().ProbStatus);
		}

		///<summary>By itself: a No and a typed name in one form, in either order: the typed one is added, and the old one stays for a person to stop.</summary>
		[TestMethod]
		[DataRow(true)]
		[DataRow(false)]
		public void EForm_ByItself_AddsAndStopsNothing(bool isNoFirst) {
			Allergy allergyOld=NewAllergy(Unique("Old"));
			string typed=Unique("Pollen");
			string old=AllergyDefs.GetDescription(allergyOld.AllergyDefNum);
			EFormField[] arrayFields=new[] { Field("allergy:"+old,"N",EnumEFormFieldType.RadioButtons),Typed("allergiesOther",typed) };
			ImportByItself(isNoFirst ? arrayFields : arrayFields.Reverse().ToArray());
			Assert.IsTrue(IsActive(allergyOld));
			Assert.AreEqual(typed,Allergies.GetAll(_patNum,showInactive:false).Single(x => x.AllergyNum!=allergyOld.AllergyNum).Reaction);
		}

		///<summary>The list has the name in another case than the form's box: the box is filled, so an untouched form stops nothing.</summary>
		[TestMethod]
		public void EForm_FilledAndNotTouched_StopsNothing() {
			string allergy=Unique("Latex");
			string problem=Unique("Asthma");
			NewAllergy(allergy.ToLower());
			NewProblem(problem.ToLower());
			EForm eForm=NewEForm(Field("allergy:"+allergy,""),Typed("allergiesOther",""),Field("problem:"+problem,""),Typed("problemsOther",""));
			EFormFiller.FillFields(eForm);
			CollectionAssert.AreEqual(new[] { "X","","X","" },eForm.ListEFormFields.Select(x => x.ValueString??"").ToList());
			Assert.AreEqual(0,Import(eForm,isImported:false).Count);
		}
		#endregion Allergies and problems of an eForm (bugs 106, 110, 111, 113)

		#region Medical history sheet (bugs 106, 112)
		///<summary>An old inactive entry stands before the active one: the active one is what the sheet is about.</summary>
		[TestMethod]
		public void Sheet_AnOldInactiveEntry_IsNotTakenForTheActiveOne() {
			string allergy=Unique("Latex");
			string problem=Unique("Asthma");
			NewAllergy(allergy,isActive:false);
			Allergy allergyActive=NewAllergy(allergy);
			NewProblem(problem,isActive:false);
			Disease diseaseActive=NewProblem(problem);
			Import(null,NewSheet(Box("allergy:"+allergy,"Y"),Box("problem:"+problem,"Y")),(form,grid) => {
				Assert.AreEqual(2,grid.ListGridRows.Count(x => x.Cells[1].Text=="Y" && x.Cells[2].Text=="Y" && x.Cells[4].Text==""));
			},isImported:false);
			//A sheet that was filled before this was right has No printed on it, so No is offered, not ticked.
			Assert.AreEqual(0,Import(null,NewSheet(Box("allergy:"+allergy,"N"),Box("problem:"+problem,"N")),isImported:false).Count);
			Sheet sheet=NewSheet(Box("allergy:"+allergy,"Y",isChecked:false),Box("allergy:"+allergy,"N",isChecked:false),Box("problem:"+problem,"Y",isChecked:false),
				Box("problem:"+problem,"N",isChecked:false));
			SheetFiller.FillFields(sheet,patient:Patients.GetPat(_patNum));
			CollectionAssert.AreEqual(new[] { "X","","X","" },sheet.SheetFields.Select(x => x.FieldValue).ToList());
			Assert.IsTrue(IsActive(allergyActive) && IsActive(diseaseActive));
		}

		[TestMethod]
		public void Sheet_ANoToWhatIsInTheChartTwice_StopsBoth() {
			string allergy=Unique("Latex");
			string problem=Unique("Asthma");
			List<Allergy> listAllergies=new List<Allergy> { NewAllergy(allergy),NewAllergy(allergy,"Rash") };
			List<Disease> listDiseases=new List<Disease> { NewProblem(problem),NewProblem(problem,"Mild") };
			List<string> listRequest=Import(null,NewSheet(Box("allergy:"+allergy.ToUpper(),"N"),Box("problem:"+problem,"N")));
			CollectionAssert.AreEqual(listAllergies.Select(x => "Stop "+x.AllergyNum).Concat(listDiseases.Select(x => "Stop "+x.DiseaseNum)).ToList(),listRequest);
			Assert.IsFalse(listAllergies.Exists(IsActive));
			Assert.IsFalse(listDiseases.Exists(IsActive));
		}

		[TestMethod]
		public void Sheet_ANoToOther_OfSeveral_IsOfferedForEach() {
			NewAllergy("Other","Kiwi");
			Allergy allergyPeanut=NewAllergy("Other","Peanut");
			Import(null,NewSheet(Box("allergy:Other","N")),(form,grid) => {
				List<string> listRows=grid.ListGridRows.Where(x => x.Cells[0].Text.StartsWith("Other")).Select(x => string.Join(" | ",x.Cells.Select(y => y.Text))).ToList();
				CollectionAssert.AreEqual(new[] { "Other (Kiwi) | Y | N | N | ","Other (Peanut) | Y | N | N | " },listRows);
				Click(form,grid,x => x.Cells[0].Text=="Other (Peanut)");
			});
			Assert.IsFalse(IsActive(allergyPeanut));
			Assert.AreEqual("Kiwi",Allergies.GetAll(_patNum,showInactive:false).Single().Reaction);
		}

		private static SheetField MedName(int number,string name) {
			return new SheetField { FieldType=SheetFieldType.OutputText,FieldName="inputMed"+number,FieldValue=name };
		}

		///<summary>One name on two lines of the sheet, No to both: both are stopped. The last one was, twice.</summary>
		[TestMethod]
		public void Sheet_NoToBothOfOneName_StopsBoth() {
			string name=Unique("Ibuprofen");
			List<MedicationPat> listMedicationPats=new List<MedicationPat> { NewMed(name,"200 mg"),NewMed(name,"600 mg") };
			Import(null,NewSheet(MedName(1,name),Box("checkMed1","N"),MedName(2,name),Box("checkMed2","N")));
			Assert.AreEqual(0,listMedicationPats.Count(IsTaken));
		}

		///<summary>No to one line and Yes to the other: the sheet shows no strength, so the patient could not say which; staff choose.</summary>
		[TestMethod]
		public void Sheet_NoToOneOfTwoStrengths_IsOffered_NotTicked() {
			string name=Unique("Ibuprofen");
			MedicationPat medicationPat200=NewMed(name,"200 mg");
			MedicationPat medicationPat600=NewMed(name,"600 mg");
			SheetField[] MakeFields() => new[] { MedName(1,name),Box("checkMed1","N"),MedName(2,name),Box("checkMed2","Y") };
			Assert.AreEqual(0,Import(null,NewSheet(MakeFields()),isImported:false).Count);
			Import(null,NewSheet(MakeFields()),(form,grid) => {
				Assert.IsTrue(grid.ListGridRows.Any(x => x.Cells[0].Text==name+" (600 mg)"));
				Click(form,grid,x => x.Cells[0].Text==name+" (200 mg)");
			});
			Assert.IsFalse(IsTaken(medicationPat200));
			Assert.IsTrue(IsTaken(medicationPat600));
		}

		///<summary>The same medication twice, without a difference: one is stopped, one stays.</summary>
		[TestMethod]
		public void Sheet_NoToOneOfTwoThatAreTheSame_StopsOne() {
			string name=Unique("Ibuprofen");
			List<MedicationPat> listMedicationPats=new List<MedicationPat> { NewMed(name),NewMed(name) };
			Import(null,NewSheet(MedName(1,name),Box("checkMed1","Y"),MedName(2,name),Box("checkMed2","N")));
			CollectionAssert.AreEqual(new[] { true,false },listMedicationPats.Select(IsTaken).ToList());
		}

		///<summary>The boxes of the sheet stand in another order than Yes, No, Yes, No: a Yes was read as the box of another medication, and the medication was stopped, or a No not taken.</summary>
		[TestMethod]
		public void Sheet_YesAndNoBoxes_InAnyOrder_AreReadAsTheirOwn() {
			MedicationPat medicationPatTaken=NewMed(Unique("Taken"));
			MedicationPat medicationPatNot=NewMed(Unique("Not taken"));
			Import(null,NewSheet(MedName(1,medicationPatTaken.MedDescript),MedName(2,medicationPatNot.MedDescript),Box("checkMed1","N",isChecked:false),Box("checkMed2","N"),
				Box("checkMed1","Y"),Box("checkMed2","Y",isChecked:false)));
			Assert.IsTrue(IsTaken(medicationPatTaken));
			Assert.IsFalse(IsTaken(medicationPatNot));
		}

		///<summary>A box in another spelling answered Yes, and one of the same allergy answered No: the Yes counts, whatever the order.</summary>
		[TestMethod]
		public void Sheet_StopsBeforeItAdds() {
			string allergy=Unique("Latex");
			NewAllergy(allergy);
			List<string> listRequest=Import(null,NewSheet(Box("allergy:"+allergy,"N"),Box("allergy:"+Unique("Pollen"),"Y"),Box("problem:"+Unique("Gout"),"Y")));
			StringAssert.StartsWith(listRequest[0],"Stop ");
			Assert.IsTrue(listRequest.Skip(1).All(x => x.StartsWith("Add ")));
			Assert.AreEqual(1,Allergies.GetAll(_patNum,showInactive:false).Count);
		}
		#endregion Medical history sheet (bugs 106, 112)

		#region A received summary (bug 114)
		///<summary>Several "Other" allergies: the one taken off the list is stopped, though another "Other" stays; it can be put back.</summary>
		[TestMethod]
		public void Reconcile_AnOtherAllergyTakenOffTheList_IsStopped_AndCanBePutBack() {
			Allergy allergyKiwi=NewAllergy("Other","Kiwi");
			Allergy allergyPeanut=NewAllergy("Other","Peanut");
			WindowRig.Run(() => {
				using FormReconcileAllergy formReconcileAllergy=new FormReconcileAllergy(Patients.GetPat(_patNum)) { ListAllergiesNew=new List<Allergy>(),ListAllergyDefsNew=new List<AllergyDef>() };
				Assert.AreNotEqual(IntPtr.Zero,formReconcileAllergy.Handle);
				WindowRig.Call(formReconcileAllergy,"FormReconcileAllergy_Load");
				List<Allergy> listReconcile=WindowRig.Get<List<Allergy>>(formReconcileAllergy,"_listAllergiesReconcile");
				listReconcile.RemoveAll(x => x.AllergyNum==allergyPeanut.AllergyNum);
				WindowRig.Call(formReconcileAllergy,"FillReconcileGrid");
				GridOD gridOD=WindowRig.Get<GridOD>(formReconcileAllergy,"gridAllergyExisting");
				gridOD.SetSelected(gridOD.ListGridRows.ToList().FindIndex(x => x.Cells.Any(y => y.Text=="Peanut")),true);
				WindowRig.Call(formReconcileAllergy,"butAddExist_Click");
				Assert.AreEqual(2,listReconcile.Count,"put back");
				listReconcile.RemoveAll(x => x.AllergyNum==allergyPeanut.AllergyNum);
				WindowRig.Call(formReconcileAllergy,"FillReconcileGrid");
				WindowRig.Call(formReconcileAllergy,"butSave_Click");
			});
			Assert.IsTrue(IsActive(allergyKiwi));
			Assert.IsFalse(IsActive(allergyPeanut));
		}

		[TestMethod]
		public void Reconcile_AnOtherProblemTakenOffTheList_IsStopped_AndCanBePutBack() {
			Disease diseaseGout=NewProblem("Other","Gout");
			Disease diseaseVertigo=NewProblem("Other","Vertigo");
			WindowRig.Run(() => {
				using FormReconcileProblem formReconcileProblem=new FormReconcileProblem(Patients.GetPat(_patNum)) { ListDiseasesNew=new List<Disease>(),ListDiseaseDefsNew=new List<DiseaseDef>() };
				Assert.AreNotEqual(IntPtr.Zero,formReconcileProblem.Handle);
				WindowRig.Call(formReconcileProblem,"FormReconcileProblem_Load");
				List<Disease> listReconcile=WindowRig.Get<List<Disease>>(formReconcileProblem,"_listDiseasesReconcile");
				listReconcile.RemoveAll(x => x.DiseaseNum==diseaseVertigo.DiseaseNum);
				WindowRig.Call(formReconcileProblem,"FillReconcileGrid");
				GridOD gridOD=WindowRig.Get<GridOD>(formReconcileProblem,"gridProbExisting");
				gridOD.SetSelected(WindowRig.Get<List<Disease>>(formReconcileProblem,"_listDiseases").FindIndex(x => x.PatNote=="Vertigo"),true);
				WindowRig.Call(formReconcileProblem,"butAddExist_Click");
				Assert.AreEqual(2,listReconcile.Count,"put back");
				listReconcile.RemoveAll(x => x.DiseaseNum==diseaseVertigo.DiseaseNum);
				WindowRig.Call(formReconcileProblem,"FillReconcileGrid");
				WindowRig.Call(formReconcileProblem,"butSave_Click");
			});
			Assert.IsTrue(IsActive(diseaseGout));
			Assert.IsFalse(IsActive(diseaseVertigo));
		}

		///<summary>The patient's problems that were entered as Other have their text beside it; a note of another problem is not its name.</summary>
		[TestMethod]
		public void Reconcile_AProblemEnteredAsOther_ShowsItsText() {
			string problem=Unique("Asthma");
			NewProblem("Other","Vertigo ");
			NewProblem("Other","");
			NewProblem(problem,"since childhood");
			WindowRig.Run(() => {
				using FormReconcileProblem formReconcileProblem=new FormReconcileProblem(Patients.GetPat(_patNum)) { ListDiseasesNew=new List<Disease>(),ListDiseaseDefsNew=new List<DiseaseDef>() };
				Assert.AreNotEqual(IntPtr.Zero,formReconcileProblem.Handle);
				WindowRig.Call(formReconcileProblem,"FormReconcileProblem_Load");
				CollectionAssert.AreEquivalent(new[] { "Other - Vertigo","Other",problem },
					WindowRig.Get<GridOD>(formReconcileProblem,"gridProbExisting").ListGridRows.Select(x => x.Cells[2].Text).ToList());
				CollectionAssert.AreEquivalent(new[] { "Other: Vertigo ","Other: ",problem+": since childhood" },
					WindowRig.Get<GridOD>(formReconcileProblem,"gridProbReconcile").ListGridRows.Select(x => x.Cells[2].Text+": "+x.Cells[3].Text).ToList());
			});
		}

		///<summary>The chart has one medication twice, both with its code: the one taken off the list is stopped; it can be put back.</summary>
		[TestMethod]
		public void Reconcile_OneOfTwoOfAMedicationTakenOffTheList_IsStopped_AndCanBePutBack() {
			Medication medication=MedicationT.CreateMedication(Unique("Listed twice"),"777003");
			Medications.RefreshCache();
			MedicationPat medicationPat200=NewMed("","200 mg",medication,777003);
			MedicationPat medicationPat600=NewMed("","600 mg",medication,777003);
			WindowRig.Run(() => {
				using FormReconcileMedication formReconcileMedication=new FormReconcileMedication(Patients.GetPat(_patNum)) { ListMedicationPatsNew=new List<MedicationPat>() };
				Assert.AreNotEqual(IntPtr.Zero,formReconcileMedication.Handle);
				WindowRig.Call(formReconcileMedication,"FormReconcileMedication_Load");
				List<MedicationPat> listReconcile=WindowRig.Get<List<MedicationPat>>(formReconcileMedication,"_listMedicationPatsReconcile");
				listReconcile.RemoveAll(x => x.MedicationPatNum==medicationPat200.MedicationPatNum);
				WindowRig.Call(formReconcileMedication,"FillReconcileGrid");
				WindowRig.Get<GridOD>(formReconcileMedication,"gridMedExisting").SetSelected(
					WindowRig.Get<List<MedicationPat>>(formReconcileMedication,"_listMedicationPats").FindIndex(x => x.MedicationPatNum==medicationPat200.MedicationPatNum),true);
				WindowRig.Call(formReconcileMedication,"butAddExist_Click");
				Assert.AreEqual(2,listReconcile.Count,"put back");
				listReconcile.RemoveAll(x => x.MedicationPatNum==medicationPat200.MedicationPatNum);
				WindowRig.Call(formReconcileMedication,"FillReconcileGrid");
				WindowRig.Call(formReconcileMedication,"butSave_Click");
			});
			Assert.IsFalse(IsTaken(medicationPat200));
			Assert.IsTrue(IsTaken(medicationPat600));
		}
		#endregion A received summary (bug 114)

		#region Definitions that staff have hidden (bug 115)
		///<summary>An allergy and a problem of the patient whose definition was hidden, with or without a new visible one of the same name beside it.</summary>
		private (Allergy allergy,Disease disease) NewOfHidden(string allergy,string problem,bool isVisibleToo) {
			Allergy allergyPat=new Allergy { PatNum=_patNum,AllergyDefNum=AllergyDefs.Insert(new AllergyDef { Description=allergy,IsHidden=true }),Reaction="",StatusIsActive=true };
			Allergies.Insert(allergyPat);
			DiseaseDef diseaseDef=new DiseaseDef { DiseaseName=problem,ICD9Code="",Icd10Code="",SnomedCode="",IsHidden=true };
			DiseaseDefs.Insert(diseaseDef);
			Disease disease=new Disease { PatNum=_patNum,DiseaseDefNum=diseaseDef.DiseaseDefNum,PatNote="",ProbStatus=ProblemStatus.Active };
			Diseases.Insert(disease);
			if(isVisibleToo) {
				AllergyDefs.Insert(new AllergyDef { Description=allergy });
				DiseaseDefs.Insert(new DiseaseDef { DiseaseName=problem,ICD9Code="",Icd10Code="",SnomedCode="" });
			}
			DiseaseDefs.RefreshCache();
			return (allergyPat,disease);
		}

		private void AssertOnly(Allergy allergy,Disease disease) {
			Assert.AreEqual(allergy.AllergyNum,Allergies.GetAll(_patNum,showInactive:true).Single().AllergyNum,"no second row");
			Assert.AreEqual(disease.DiseaseNum,Diseases.Refresh(_patNum,showActiveOnly:false).Single().DiseaseNum,"no second row");
			Assert.IsTrue(IsActive(allergy) && IsActive(disease));
		}

		///<summary>The form is filled with them, so a patient who changes nothing keeps them, without a second row; in the check boxes and in the typed boxes.</summary>
		[TestMethod]
		[DataRow(false,false)]
		[DataRow(false,true)]
		[DataRow(true,false)]
		[DataRow(true,true)]
		public void EForm_WhatIsHiddenInTheList_StaysWhenThePatientConfirmsIt(bool isVisibleToo,bool isCheckBox) {
			string allergyName=Unique("Latex");
			string problemName=Unique("Asthma");
			(Allergy allergy,Disease disease)=NewOfHidden(allergyName,problemName,isVisibleToo);
			EForm eForm=NewEForm(Field("allergiesNone",""),Typed("allergiesOther",""),Field("problemsNone",""),Typed("problemsOther",""));
			if(isCheckBox) {
				eForm.ListEFormFields.Add(Field("allergy:"+allergyName,""));
				eForm.ListEFormFields.Add(Field("problem:"+problemName,""));
			}
			EFormFiller.FillFields(eForm);
			CollectionAssert.AreEqual(isCheckBox ? new[] { "","","","","X","X" } : new[] { "",allergyName,"",problemName },eForm.ListEFormFields.Select(x => x.ValueString??"").ToList());
			Assert.AreEqual(0,Import(eForm,isImported:false).Count);
			AssertOnly(allergy,disease);
			Assert.AreEqual(0,ImportByItself(eForm.ListEFormFields.ToArray()).Count);
			AssertOnly(allergy,disease);
		}

		///<summary>A No, or an emptied box, stops the patient's own entry in the window, though its definition is hidden and a visible one has the name. By itself nothing is stopped, and nothing added.</summary>
		[TestMethod]
		[DataRow(false,false)]
		[DataRow(false,true)]
		[DataRow(true,false)]
		[DataRow(true,true)]
		public void EForm_ANoToWhatIsHiddenInTheList_StopsItInTheWindow(bool isVisibleToo,bool isWindow) {
			string allergyName=Unique("Latex");
			string problemName=Unique("Asthma");
			(Allergy allergy,Disease disease)=NewOfHidden(allergyName,problemName,isVisibleToo);
			EFormField[] arrayFields=new[] { Field("allergy:"+allergyName,""),Field("problem:"+problemName,"") };
			if(isWindow) {
				CollectionAssert.AreEqual(new[] { "Stop "+allergy.AllergyNum,"Stop "+disease.DiseaseNum },Import(NewEForm(arrayFields)));
			}
			else {
				ImportByItself(arrayFields);
			}
			Assert.AreEqual((!isWindow,!isWindow),(IsActive(allergy),IsActive(disease)));
			Assert.AreEqual(1,Allergies.GetAll(_patNum,showInactive:true).Count);
			Assert.AreEqual(1,Diseases.Refresh(_patNum,showActiveOnly:false).Count);
		}

		///<summary>"Other" itself was hidden and made anew: what is already in the chart as "Other" is not added a second time under the new one.</summary>
		[TestMethod]
		public void EForm_AHiddenOther_IsNotAddedAgainUnderTheVisibleOne() {
			List<AllergyDef> listAllergyDefs=AllergyDefs.GetAll(includeHidden:true).FindAll(x => x.Description=="Other");
			List<DiseaseDef> listDiseaseDefs=DiseaseDefs.GetWhere(x => x.DiseaseName=="Other");
			AllergyDef allergyDefHidden=new AllergyDef { Description="Other",IsHidden=true };
			DiseaseDef diseaseDefHidden=new DiseaseDef { DiseaseName="Other",ICD9Code="",Icd10Code="",SnomedCode="",IsHidden=true };
			GetAllergyDefNum("Other");//a visible one
			GetDiseaseDefNum("Other");
			AllergyDefs.Insert(allergyDefHidden);
			DiseaseDefs.Insert(diseaseDefHidden);
			DiseaseDefs.RefreshCache();
			try {
				string kiwi=Unique("Kiwi");
				string vertigo=Unique("Vertigo");
				Allergy allergy=new Allergy { PatNum=_patNum,AllergyDefNum=allergyDefHidden.AllergyDefNum,Reaction=kiwi,StatusIsActive=true };
				Allergies.Insert(allergy);
				Disease disease=new Disease { PatNum=_patNum,DiseaseDefNum=diseaseDefHidden.DiseaseDefNum,PatNote=vertigo,ProbStatus=ProblemStatus.Active };
				Diseases.Insert(disease);
				SayOnAForm(vertigo);
				EForm eForm=NewEForm(Typed("allergiesOther",""),Typed("problemsOther",""));
				EFormFiller.FillFields(eForm);
				CollectionAssert.AreEqual(new[] { kiwi,vertigo },eForm.ListEFormFields.Select(x => x.ValueString).ToList());
				Assert.AreEqual(0,Import(eForm,isImported:false).Count);
				ImportByItself(eForm.ListEFormFields.ToArray());
				AssertOnly(allergy,disease);
			}
			finally {
				Allergies.GetAll(_patNum,showInactive:true).ForEach(x => Allergies.Delete(x.AllergyNum));
				Diseases.Refresh(_patNum,showActiveOnly:false).ForEach(x => Diseases.Delete(x));
				DataCore.NonQ("DELETE FROM allergydef WHERE AllergyDefNum="+allergyDefHidden.AllergyDefNum);
				DataCore.NonQ("DELETE FROM diseasedef WHERE DiseaseDefNum="+diseaseDefHidden.DiseaseDefNum);
				DiseaseDefs.RefreshCache();
			}
		}

		///<summary>A hidden medication is on the filled form, so an untouched form keeps it; left out, it is stopped.</summary>
		[TestMethod]
		[DataRow(true)]
		[DataRow(false)]
		public void EForm_AHiddenMedication_StaysUnlessItIsLeftOut(bool isLeftOut) {
			Medication medication=MedicationT.CreateMedication(Unique("Hidden"));
			medication.IsHidden=true;
			Medications.Update(medication);
			Medications.RefreshCache();
			MedicationPat medicationPat=NewMed("","200 mg",medication);
			EForm eForm=NewMedForm(new EFormMedListLayout { PrefillCol1=true,ImportCol1=true });
			EFormFiller.FillFields(eForm);
			StringAssert.Contains(eForm.ListEFormFields[0].ValueString,medication.MedName);
			if(isLeftOut) {
				eForm.ListEFormFields[0].ValueString="[]";
			}
			List<string> listRequest=Import(eForm);
			Assert.AreEqual(isLeftOut ? 1 : 0,listRequest.Count);
			Assert.AreEqual(!isLeftOut,IsTaken(medicationPat));
			Assert.AreEqual(1,MedicationPats.Refresh(_patNum,includeDiscontinued:true).Count);
		}

		///<summary>A medical history sheet, filled, with a hidden allergy, problem and medication: Yes to all changes nothing, No stops each.</summary>
		[TestMethod]
		[DataRow("Y")]
		[DataRow("N")]
		public void Sheet_WhatIsHiddenInTheList_FollowsTheAnswer(string answer) {
			string allergyName=Unique("Latex");
			string problemName=Unique("Asthma");
			(Allergy allergy,Disease disease)=NewOfHidden(allergyName,problemName,isVisibleToo:true);
			Medication medication=MedicationT.CreateMedication(Unique("Hidden"));
			medication.IsHidden=true;
			Medications.Update(medication);
			Medications.RefreshCache();
			MedicationPat medicationPat=NewMed("","",medication);
			Sheet sheet=NewSheet(Box("allergy:"+allergyName,"Y",isChecked:false),Box("problem:"+problemName,"Y",isChecked:false),
				new SheetField { FieldType=SheetFieldType.InputField,FieldName="inputMed1",FieldValue="" });
			SheetFiller.FillFields(sheet,patient:Patients.GetPat(_patNum));
			CollectionAssert.AreEqual(new[] { "X","X",medication.MedName },sheet.SheetFields.Select(x => x.FieldValue).ToList());
			List<string> listRequest=Import(null,NewSheet(Box("allergy:"+allergyName,answer),Box("problem:"+problemName,answer),MedName(1,medication.MedName),Box("checkMed1",answer)));
			Assert.AreEqual(answer=="Y" ? 0 : 3,listRequest.Count);
			Assert.IsTrue(answer=="Y"==IsActive(allergy) && answer=="Y"==IsActive(disease) && answer=="Y"==IsTaken(medicationPat));
			Assert.AreEqual(1,Allergies.GetAll(_patNum,showInactive:true).Count);
			Assert.AreEqual(1,Diseases.Refresh(_patNum,showActiveOnly:false).Count);
		}

		///<summary>A received summary names an allergy and a problem the patient has under a hidden definition: they are not added again, and stay.</summary>
		[TestMethod]
		public void Reconcile_WhatIsHiddenInTheList_IsNotAddedAgain() {
			string allergyName=Unique("Latex");
			string problemName=Unique("Asthma");
			(Allergy allergy,Disease disease)=NewOfHidden(allergyName,problemName,isVisibleToo:true);
			WindowRig.Run(() => {
				using FormReconcileAllergy formReconcileAllergy=new FormReconcileAllergy(Patients.GetPat(_patNum)) { ListAllergiesNew=new List<Allergy> { new Allergy { StatusIsActive=true,Reaction="" } },
					ListAllergyDefsNew=new List<AllergyDef> { new AllergyDef { Description=allergyName } } };
				Assert.AreNotEqual(IntPtr.Zero,formReconcileAllergy.Handle);
				WindowRig.Call(formReconcileAllergy,"FormReconcileAllergy_Load");
				Assert.AreEqual(1,WindowRig.Get<List<Allergy>>(formReconcileAllergy,"_listAllergiesReconcile").Count);
				WindowRig.Call(formReconcileAllergy,"butSave_Click");
				using FormReconcileProblem formReconcileProblem=new FormReconcileProblem(Patients.GetPat(_patNum)) { ListDiseasesNew=new List<Disease> { new Disease { PatNote="" } },
					ListDiseaseDefsNew=new List<DiseaseDef> { new DiseaseDef { DiseaseName=problemName } } };
				Assert.AreNotEqual(IntPtr.Zero,formReconcileProblem.Handle);
				WindowRig.Call(formReconcileProblem,"FormReconcileProblem_Load");
				Assert.AreEqual(1,WindowRig.Get<List<Disease>>(formReconcileProblem,"_listDiseasesReconcile").Count);
				WindowRig.Call(formReconcileProblem,"butSave_Click");
			});
			AssertOnly(allergy,disease);
		}

		///<summary>An HL7 message names a drug allergy the patient has under a hidden definition of the same medication: it is not added again.</summary>
		[TestMethod]
		public void Message_ADrugAllergyThatIsHiddenInTheList_IsNotAddedAgain() {
			Medication medication=MedicationT.CreateMedication(Unique("Penicillin"),"777106");
			Medications.RefreshCache();
			AllergyDef allergyDefHidden=new AllergyDef { Description=medication.MedName,MedicationNum=medication.MedicationNum,SnomedType=SnomedAllergy.DrugAllergy,IsHidden=true };
			AllergyDefs.Insert(allergyDefHidden);
			AllergyDef allergyDef=new AllergyDef { Description=medication.MedName,MedicationNum=medication.MedicationNum,SnomedType=SnomedAllergy.DrugAllergy };
			AllergyDefs.Insert(allergyDef);
			Assert.AreEqual(allergyDef.AllergyDefNum,AllergyDefs.GetAllergyDefFromRxnorm(777106).AllergyDefNum,"a new one goes on the visible definition");
			Allergy allergy=new Allergy { PatNum=_patNum,AllergyDefNum=allergyDefHidden.AllergyDefNum,Reaction="",StatusIsActive=true };
			Allergies.Insert(allergy);
			HL7DefSegment hl7DefSegment=new HL7DefSegment { SegmentName=SegmentNameHL7.AL1 };
			hl7DefSegment.hl7DefFields=new List<HL7DefField> { new HL7DefField { FieldName="allergenType",OrdinalPos=2 },new HL7DefField { FieldName="allergenRxNorm",OrdinalPos=3 } };
			OpenPmsDentalBusiness.HL7.MessageParser.ProcessAL1(Patients.GetPat(_patNum),hl7DefSegment,new OpenPmsDentalBusiness.HL7.SegmentHL7("AL1|1|DA|777106^Penicillin^RXNORM"));
			Assert.AreEqual(allergy.AllergyNum,Allergies.GetAll(_patNum,showInactive:true).Single().AllergyNum);
		}
		#endregion Definitions that staff have hidden (bug 115)

		///<summary>The counts of the port note BUGS-CHART, on what the import left before it was right: a medication and a problem stopped yesterday by an import of today, and an allergy
		///under a hidden and a visible definition.</summary>
		[TestMethod]
		public void TheCountsOfThePortNote_FindWhatWasStoppedByMistake() {
			DirectoryInfo directoryInfo=new DirectoryInfo(AppContext.BaseDirectory);
			while(!File.Exists(Path.Combine(directoryInfo.FullName,"docs","port-notes","BUGS-CHART.md"))) {
				directoryInfo=directoryInfo.Parent!;
			}
			string text=File.ReadAllText(Path.Combine(directoryInfo.FullName,"docs","port-notes","BUGS-CHART.md"));
			text=text.Substring(text.IndexOf("**Charts to look at**",StringComparison.Ordinal));
			int start=text.IndexOf("```sql",StringComparison.Ordinal)+6;
			string[] arrayQueries=text.Substring(start,text.IndexOf("```",start,StringComparison.Ordinal)-start).Split(new[] { ';' },StringSplitOptions.RemoveEmptyEntries)
				.Where(x => x.Trim()!="").ToArray();
			List<int> Count() => arrayQueries.Select(x => int.Parse(DataCore.GetTable(x).Rows[0][0].ToString()!)).ToList();
			List<int> listBefore=Count();
			Assert.AreEqual(3,listBefore.Count);
			MedicationPat medicationPatNamed=NewMed(Unique("Named"));
			MedicationPat medicationPatLeftOut=NewMed(Unique("Left out"));
			Disease diseaseComma=NewProblem("Other","Hip, replaced");
			Disease diseaseLeftOut=NewProblem("Other","Vertigo");
			EForm eForm=NewMedForm(null,(medicationPatNamed.MedDescript,""));
			eForm.ListEFormFields.Add(Typed("problemsOther",""));
			eForm.EFormNum=EForms.Insert(eForm);
			foreach(EFormField eFormField in eForm.ListEFormFields) {
				eFormField.EFormNum=eForm.EFormNum;
				eFormField.PatNum=_patNum;
				EFormFields.Insert(eFormField);
			}
			SecurityLogs.MakeLogEntry(EnumPermType.EFormImport,_patNum,"Synthetic",eForm.EFormNum,DateTime.MinValue);
			CollectionAssert.AreEqual(listBefore,Count());
			foreach(MedicationPat medicationPat in new[] { medicationPatNamed,medicationPatLeftOut }) {
				MedicationPats.Discontinue(medicationPat);
			}
			foreach(Disease disease in new[] { diseaseComma,diseaseLeftOut }) {
				disease.ProbStatus=ProblemStatus.Inactive;
				disease.DateStop=DateTime.Today.AddDays(-1);
				Diseases.Update(disease);
			}
			string allergyName=Unique("Latex");
			NewOfHidden(allergyName,Unique("Asthma"),isVisibleToo:true);
			NewAllergy(allergyName);
			CollectionAssert.AreEqual(listBefore.ConvertAll(x => x+1),Count());
		}
	}
}
