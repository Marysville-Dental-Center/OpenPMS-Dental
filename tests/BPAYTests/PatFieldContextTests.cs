// MA-ROUTE-PAT: createPatField, updatePatField and deletePatField through the OpenPMS API say when the program itself writes a patient's field: the import of a
// filled form, and CareCredit's own fields. The callers themselves on the scratch database (BPayDb), against the fake API. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsApi.Tests;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Rows;

namespace BPAYTests {
	[TestClass]
	public class PatFieldContextTests {
		private Patient _patient=null!;

		[TestInitialize]
		public void TestInitialize() {
			BPayDb.Begin();
			BPayDb.LogInWith(EnumPermType.PatientFieldEdit);
			_patient=BPayDb.CreatePatient("PatField");
		}

		///<summary>With the patients' area on, against a fake API that serves its rows.</summary>
		private static void WithApi(Action<PatientsKit> action) {
			Func<ApiArea,bool>? funcWas=ApiRouting.FuncIsRoutedOverride;
			ApiTestKit.MakeCertificates();
			try {
				using PatientsKit kit=new PatientsKit();
				action(kit);
			}
			finally {
				ApiTestKit.AssemblyCleanup();
				ApiRouting.FuncIsRoutedOverride=funcWas;
				Cache.Refresh(InvalidType.Security);//the kit has users of its own
			}
		}

		///<summary>A field that is stored, in this database and with the API.</summary>
		private static PatField AddStored(PatientsKit kit,long patNum,string fieldName,string value) {
			PatField patField=new PatField { PatNum=patNum,FieldName=fieldName,FieldValue=value };
			patField.PatFieldNum=kit.Rows.Add(ApiRowTables.Get<PatField>(),new JsonObject { ["PatNum"]=patNum,["FieldName"]=fieldName,["FieldValue"]=value });
			DataCore.NonQ("DELETE FROM patfield WHERE PatFieldNum="+POut.Long(patField.PatFieldNum));
			OpenPmsDentalBusiness.Crud.PatFieldCrud.Insert(patField,useExistingPK:true);
			return patField;
		}

		private static PatFieldDef MakeDef(string fieldName,PatFieldType patFieldType) {
			PatFieldDef patFieldDef=new PatFieldDef { FieldName=fieldName,FieldType=patFieldType,PickList="" };
			patFieldDef.PatFieldDefNum=PatFieldDefs.Insert(patFieldDef);
			return patFieldDef;
		}

		private static string FindRoot() {
			System.IO.DirectoryInfo? directoryInfo=new System.IO.DirectoryInfo(AppContext.BaseDirectory);
			while(directoryInfo!=null && !System.IO.Directory.Exists(System.IO.Path.Combine(directoryInfo.FullName,"db","migrations"))) {
				directoryInfo=directoryInfo.Parent;
			}
			return directoryInfo?.FullName??throw new InvalidOperationException("The repository root was not found.");
		}

		[TestMethod]
		public void TheImportOfAForm_SaysSo_ForEachField() {
			WithApi(kit => {
				PatField patFieldOther=AddStored(kit,_patient.PatNum,"Hobby","chess");
				PatField patFieldGone=AddStored(kit,_patient.PatNum,"Nickname","Al");
				kit.TakeRequests();
				List<EFormPatFieldImport> listImports=new List<(string name,string value)> { ("Shoe size","9"),("Hobby","kites"),("Nickname","") }
					.Select(x => new EFormPatFieldImport { FieldName=x.name,ValueNew=x.value,PatFieldDef=new PatFieldDef { FieldName=x.name } }).ToList();
				Assert.AreEqual(3,EFormPatFields.Import(_patient.PatNum,listImports,"eForm #1 (Synthetic form)").Count);
				kit.AssertRequests("POST /patfields?Context=FormImport",
					"GET /patfields/"+patFieldOther.PatFieldNum,"PUT /patfields/"+patFieldOther.PatFieldNum+"?Context=FormImport",
					"GET /patfields/"+patFieldGone.PatFieldNum,"DELETE /patfields/"+patFieldGone.PatFieldNum+"?Context=FormImport");
			});
		}

		[TestMethod]
		public void CareCreditsFields_SaySo() {
			Patient patientMinor=BPayDb.CreatePatient("PatFieldMinor",_patient.PatNum);
			Patient patientOld=patientMinor.Copy();
			patientMinor.Birthdate=DateTime.Today.AddYears(-9);
			Patients.Update(patientMinor,patientOld);
			long programNum=Programs.GetProgramNum(ProgramName.CareCredit);
			foreach(PatFieldType patFieldType in PatFieldDefs.GetListPatFieldTypesCareCredit()) {
				string desc=ProgramProperties.PropertyDescs.CareCredit.GetForPatFieldType(patFieldType);
				DataCore.NonQ("DELETE FROM programproperty WHERE ProgramNum="+POut.Long(programNum)+" AND PropertyDesc='"+POut.String(desc)+"'");
				DataCore.NonQ("INSERT INTO programproperty (ProgramNum,PropertyDesc,PropertyValue,ComputerName,ClinicNum,IsMasked,IsHighSecurity) VALUES ("+POut.Long(programNum)+",'"
					+POut.String(desc)+"','"+POut.Long(MakeDef("Synthetic "+patFieldType,patFieldType).PatFieldDefNum)+"','',0,0,0)");
			}
			Cache.Refresh(InvalidType.Programs,InvalidType.PatFields);
			WithApi(kit => {
				CareCreditWebResponses.UpdateCareCreditPatField("Approved",_patient.PatNum,isBatch:true);
				kit.AssertRequests("POST /patfields?Context=CareCredit","POST /patfields?Context=CareCredit");//the minor's too
				CareCreditWebResponses.UpsertPreApprovalAmt(500,_patient.PatNum);
				kit.AssertRequests("POST /patfields?Context=CareCredit","POST /patfields?Context=CareCredit");//and that there is no available credit
				PatField patField=AddStored(kit,_patient.PatNum,"Synthetic "+PatFieldType.CareCreditStatus,"Pending");
				kit.TakeRequests();
				CareCreditWebResponses.UpdateCareCreditPatField("Approved",_patient.PatNum,isBatch:false);
				kit.AssertRequests("GET /patfields/"+patField.PatFieldNum,"PUT /patfields/"+patField.PatFieldNum+"?Context=CareCredit");
			});
		}

		///<summary>A person changes a field in a window: nothing beside the request.</summary>
		[TestMethod]
		public void AWindow_SendsNoContext() {
			WithApi(kit => {
				PatField patField=new PatField { PatNum=_patient.PatNum,FieldName="Shoe size",FieldValue="8" };
				PatFields.Insert(patField);
				PatField patFieldOld=patField.Copy();
				patField.FieldValue="9";
				PatFields.Update(patField,patFieldOld);
				PatFields.Delete(patField);
				string path="/patfields/"+patField.PatFieldNum;
				kit.AssertRequests("POST /patfields","GET "+path,"PUT "+path,"GET "+path,"DELETE "+path);
			});
			foreach(string window in new[] { "Check","Currency","Date","","Pick" }) {
				string source=System.IO.File.ReadAllText(System.IO.Path.Combine(FindRoot(),"OpenPmsDental","Forms","FormPatField"+window+"Edit.cs"));
				StringAssert.Contains(source,"PatFields.Insert(_patField)");
				StringAssert.Contains(source,"PatFields.Update(_patField,_patFieldOld)");
				StringAssert.Contains(source,"PatFields.Delete(_patField)");
			}
		}
	}
}
