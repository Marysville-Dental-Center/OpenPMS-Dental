// MA-ROUTE-1 (docs/specs/api-setup-lists-1.md, sections 6.2 and 11): the plain tables of the setup lists through the business classes, against the fake
// API's plain resources: what is sent, what the row holds afterwards, a refusal in the program's words, and the direct code while the area is off. No
// database exists in this suite, so a routed writer that touches one fails. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Rows;
using OpenPmsDentalBusiness.Api.SetupLists;
using B=OpenPmsDentalBusiness;

namespace OpenPmsApi.Tests {
	///<summary>A signed-in session to a fake API that serves the setup lists, with the area routed. Disposed, everything is as before.</summary>
	public sealed class SetupListsKit:IDisposable {
		private readonly ApiTransport _transport;
		public FakeApiServer Server { get; }
		public FakeRowsApi Rows { get; }
		public FakeSetupListsApi Lists { get; }
		public List<string> ListLog { get; }=new List<string>();

		public SetupListsKit() {
			Server=ApiTestKit.StartServer();
			Rows=new FakeRowsApi(ApiRowTables.All.ToArray());
			Lists=new FakeSetupListsApi();
			Server.Rows=Rows;
			Server.SetupLists=Lists;
			_transport=ApiTestKit.CreateTransport(Server.Address,ListLog);
			ApiSession apiSession=ApiSession.Open(_transport,TimeProvider.System,7,ApiAuthMethod.Password,"WORKSTATION-1",null);
			ApiRows.FuncGetSessionOverride=() => apiSession;
			ApiRouting.FuncIsRoutedOverride=x => x==ApiArea.SetupLists;
			Server.ClearRequests();
		}

		public void Dispose() {
			ApiRouting.FuncIsRoutedOverride=null;
			ApiRows.FuncGetSessionOverride=null;
			_transport.Dispose();
			Server.Dispose();
		}

		///<summary>"METHOD path" of every request since the last call, and forgets them.</summary>
		public List<string> TakeRequests() {
			List<string> listRequests=Server.GetRequests().Select(x => x.Method+" "+x.PathAndQuery.Substring("/api/v1".Length)).ToList();
			Server.ClearRequests();
			return listRequests;
		}

		///<summary>The body of the last request that had one.</summary>
		public JsonObject GetBody() {
			return JsonNode.Parse(Server.GetRequests().Last(x => x.Body!="").Body)!.AsObject();
		}

		public static T Copy<T>(T row) where T:B.TableBase,new() {
			return SetupListRefusal.CopyOf(row);
		}
	}

	[TestClass]
	public class SetupListsRowsTests {
		private SetupListsKit _kit=null!;

		[TestInitialize]
		public void TestInitialize() {
			_kit=new SetupListsKit();
		}

		[TestCleanup]
		public void TestCleanup() {
			_kit.Dispose();
		}

		///<summary>One plain table through its business class: added, one column changed, deleted.</summary>
		private void Walk<T>(T row,Func<T,long> funcInsert,Func<T,long> funcGetKey,Action<T> actionChange,Action<T,T> actionUpdate,Action<T> actionDelete,string columnChanged)
			where T:B.TableBase,new()
		{
			ApiRowTable apiRowTable=ApiRowTables.Get(typeof(T));
			string name=typeof(T).Name;
			long key=funcInsert(row);
			Assert.AreEqual(key,funcGetKey(row),name+": the new key is put into the row.");
			Assert.IsNotNull(_kit.Rows.Get(apiRowTable,key),name);
			CollectionAssert.AreEqual(new[] { "POST "+apiRowTable.Collection },_kit.TakeRequests(),name);
			T rowOld=SetupListsKit.Copy(row);
			actionChange(row);
			actionUpdate(row,rowOld);
			CollectionAssert.AreEqual(new[] { columnChanged },_kit.GetBody().Select(x => x.Key).ToList(),name);
			string path=apiRowTable.Collection+"/"+key;
			CollectionAssert.AreEqual(new[] { "GET "+path,"PUT "+path },_kit.TakeRequests(),name);
			//Someone else changed it since the window opened.
			T rowNew=SetupListsKit.Copy(row);
			actionChange(rowNew);
			ApiPreconditionFailedException ex=Assert.ThrowsExactly<ApiPreconditionFailedException>(() => actionUpdate(rowNew,rowOld),name);
			Assert.AreEqual("This item was changed on another computer. Close it and open it again to see the change.",ex.Message,name);
			_kit.TakeRequests();
			actionDelete(row);
			Assert.IsNull(_kit.Rows.Get(apiRowTable,key),name);
			CollectionAssert.AreEqual(new[] { "GET "+path,"DELETE "+path },_kit.TakeRequests(),name);
		}

		[TestMethod]
		public void PlainTables_Routed_EveryWriterThroughTheApi_WithNoDatabase() {
			Walk(new B.Contact { LName="Example Dental Supply",Category=3 },B.Contacts.Insert,x => x.ContactNum,x => x.Notes+="n",B.Contacts.Update,B.Contacts.Delete,"Notes");
			Walk(new B.StateAbbr { Description="Washington",Abbr="WA" },B.StateAbbrs.Insert,x => x.StateAbbrNum,x => x.Abbr+="1",B.StateAbbrs.Update,
				x => B.StateAbbrs.Delete(x.StateAbbrNum),"Abbr");
			Walk(new B.Letter { Description="Welcome",BodyText="Hello" },B.Letters.Insert,x => x.LetterNum,x => x.BodyText+=".",B.Letters.Update,B.Letters.Delete,"BodyText");
			Walk(new B.Site { Description="Example School" },B.Sites.Insert,x => x.SiteNum,x => x.Note+="n",B.Sites.Update,x => B.Sites.DeleteObject(x.SiteNum),"Note");
			Walk(new B.County { CountyName="Example" },B.Counties.Insert,x => x.CountyNum,x => x.CountyName+="x",B.Counties.Update,B.Counties.Delete,"CountyName");
			Walk(new B.DictCustom { WordText="exampleword" },B.DictCustoms.Insert,x => x.DictCustomNum,x => x.WordText+="s",B.DictCustoms.Update,
				x => B.DictCustoms.Delete(x.DictCustomNum),"WordText");
			Walk(new B.Equipment { Description="Chair",SerialNumber="A1",DatePurchased=new DateTime(2026,1,5) },B.Equipments.Insert,x => x.EquipmentNum,x => x.Status+="s",
				B.Equipments.Update,B.Equipments.Delete,"Status");
			Walk(new B.LanguageForeign { ClassType="FormExample",English="Save",Culture="es-MX",Translation="Guardar" },B.LanguageForeigns.Insert,x => x.LanguageForeignNum,
				x => x.Comments+="c",B.LanguageForeigns.Update,B.LanguageForeigns.Delete,"Comments");
			Walk(new B.Cert { Description="Radiology",CertCategoryNum=4 },B.Certs.Insert,x => x.CertNum,x => x.WikiPageLink+="w",B.Certs.Update,
				x => B.Certs.Delete(x.CertNum),"WikiPageLink");
			Walk(new B.CertEmployee { CertNum=4,EmployeeNum=5,DateCompleted=new DateTime(2026,1,5) },B.CertEmployees.Insert,x => x.CertEmployeeNum,x => x.Note+="n",
				B.CertEmployees.Update,x => B.CertEmployees.Delete(x.CertEmployeeNum),"Note");
			Walk(new B.AutoNoteControl { Descript="Shade",ControlType="Text" },B.AutoNoteControls.Insert,x => x.AutoNoteControlNum,x => x.ControlLabel+="l",
				B.AutoNoteControls.Update,x => B.AutoNoteControls.Delete(x.AutoNoteControlNum),"ControlLabel");
			Walk(new B.AutoNote { AutoNoteName="Crown",MainText="Prep" },B.AutoNotes.Insert,x => x.AutoNoteNum,x => x.MainText+="t",B.AutoNotes.Update,
				x => B.AutoNotes.Delete(x.AutoNoteNum),"MainText");
		}

		[TestMethod]
		public void TheAreaOff_TheDirectCodeRuns_AndTheApiIsNotCalled() {
			ApiRouting.FuncIsRoutedOverride=x => false;
			Action[] arrayWriters=new Action[] {//a row, a record with its rows, a definition: each waits for a database that is not there
				() => B.StateAbbrs.Update(new B.StateAbbr { StateAbbrNum=1 },new B.StateAbbr { StateAbbrNum=1 }),
				() => B.LetterMerges.SaveWithFields(new B.LetterMerge(),null,new List<string>(),new List<string>()),
				() => B.Defs.Insert(new B.Def()),
			};
			foreach(Action action in arrayWriters) {
				Exception? exception=null;
				try {
					action();
				}
				catch(Exception ex) {
					exception=ex;
				}
				Assert.IsNotNull(exception,"The direct code writes to a database, and this suite has none.");
				Assert.IsNotInstanceOfType<ApiException>(exception);
			}
			Assert.AreEqual(0,_kit.TakeRequests().Count);
		}

		#region Rules of a table
		[TestMethod]
		public void CertEmployee_TheUserWhoSaves_IsTheApisToWrite() {
			B.CertEmployee certEmployee=new B.CertEmployee { CertNum=4,EmployeeNum=5,DateCompleted=new DateTime(2026,1,5) };
			B.CertEmployees.Insert(certEmployee);
			Assert.IsFalse(_kit.GetBody().ContainsKey("UserNum"));
			B.CertEmployee certEmployeeOld=SetupListsKit.Copy(certEmployee);
			certEmployee.UserNum=9;//as the window sets it for every save
			certEmployee.Note="Renewed";
			B.CertEmployees.Update(certEmployee,certEmployeeOld);
			CollectionAssert.AreEqual(new[] { "Note" },_kit.GetBody().Select(x => x.Key).ToList());
			Assert.AreEqual(9L,certEmployee.UserNum);
		}

		[TestMethod]
		public void Site_InUse_IsRefusedInTheProgramsWords_WithThePatientsNames() {
			B.Site site=new B.Site { Description="Example School" };
			B.Sites.Insert(site);
			_kit.Rows.DictInUse[site.SiteNum]=new JsonArray(
				new JsonObject { ["kind"]="Patient",["num"]=501,["text"]="patient 501",["name"]="Alex Sampleton" },
				new JsonObject { ["kind"]="Patient",["num"]=502,["text"]="patient 502",["name"]="Not To Be Seen",["withheld"]=true });
			_kit.Rows.CountInUse=5;
			ApplicationException ex=Assert.ThrowsExactly<ApplicationException>(() => B.Sites.DeleteObject(site.SiteNum));
			Assert.AreEqual("Site is already in use by patient(s). Not allowed to delete. Alex Sampleton, patient 502, and 3 more",ex.Message);
		}

		[TestMethod]
		public void CountyAndCert_InUse_AreRefusedInTheProgramsWords() {
			B.County county=new B.County { CountyName="Example" };
			B.Counties.Insert(county);
			_kit.Rows.DictInUse[county.CountyNum]=new JsonArray(new JsonObject { ["kind"]="Patient",["num"]=501,["text"]="patient 501",["name"]="Sampleton, Alex" });
			_kit.Rows.CountInUse=1;
			Assert.AreEqual("Cannot delete County because it is already in use by the following patients: \rSampleton, Alex",
				Assert.ThrowsExactly<ApiException>(() => B.Counties.Delete(county)).Message);
			B.Cert cert=new B.Cert { Description="Radiology" };
			B.Certs.Insert(cert);
			_kit.Rows.DictInUse[cert.CertNum]=new JsonArray();
			Assert.AreEqual("Certificiation is still in use, remove Certification from all applicable employees first.",
				Assert.ThrowsExactly<ApiException>(() => B.Certs.Delete(cert.CertNum)).Message);
		}

		[TestMethod]
		public void Certs_SetOrder_SendsThoseThatMove_InOneRequest() {
			List<B.Cert> listCerts=new List<B.Cert> { new B.Cert { CertNum=11,ItemOrder=0 },new B.Cert { CertNum=13,ItemOrder=2 },new B.Cert { CertNum=12,ItemOrder=1 } };
			_kit.Lists.Serve(ApiOperations.ReorderCerts,x => null);
			B.Certs.SetOrder(listCerts);
			Assert.AreEqual("{\"Items\":[{\"CertNum\":13,\"ItemOrder\":1},{\"CertNum\":12,\"ItemOrder\":2}]}",_kit.GetBody().ToJsonString());
			CollectionAssert.AreEqual(new[] { 0,1,2 },listCerts.Select(x => x.ItemOrder).ToList());
			_kit.TakeRequests();
			B.Certs.SetOrder(listCerts);
			Assert.AreEqual(0,_kit.TakeRequests().Count,"Nothing moved.");
		}

		[TestMethod]
		public void InsPlanPreferences_OneRequestForManyPlans_ValueOrNull() {
			_kit.Lists.Serve(ApiOperations.SetInsPlanPreferences,x => null);
			B.InsPlanPreferences.UpsertMany(77,B.InsPlanPrefFKeyType.ProcCodeNoBillIns,new List<long> { 1,2,2 },"1");
			Assert.AreEqual("{\"PlanNums\":[1,2],\"FKeyType\":\"ProcCodeNoBillIns\",\"FKey\":77,\"ValueString\":\"1\"}",_kit.GetBody().ToJsonString());
			B.InsPlanPreferences.DeleteMany(77,B.InsPlanPrefFKeyType.ProcCodeNoBillIns,new List<long> { 1 });
			Assert.IsTrue(_kit.GetBody().ContainsKey("ValueString") && _kit.GetBody()["ValueString"]==null,"Null removes the override.");
			_kit.TakeRequests();
			B.InsPlanPreferences.DeleteMany(77,B.InsPlanPrefFKeyType.ProcCodeNoBillIns,Enumerable.Range(1,ApiSetupRecords.PlanNumsMax+1).Select(x => (long)x).ToList());
			Assert.AreEqual(2,_kit.TakeRequests().Count,"More plans than one request takes go in two.");
		}

		[TestMethod]
		public void PharmClinic_OfAPrescription_IsAdded() {
			B.PharmClinic pharmClinic=new B.PharmClinic(5,0);
			B.PharmClinics.Insert(pharmClinic);
			Assert.IsTrue(pharmClinic.PharmClinicNum>0);
			Assert.IsNull(_kit.GetBody()["ClinicNum"],"No clinic is null.");
		}

		[TestMethod]
		public void AutoNote_Moved_SendsItsCategoryAlone_WhateverElseSomeoneChanged() {
			long key=_kit.Rows.Add(ApiRowTables.Get(typeof(B.AutoNote)),new JsonObject { ["AutoNoteName"]="Crown",["MainText"]="Changed elsewhere",["Category"]=3 });
			B.AutoNotes.UpdateCategory(key,0);
			Assert.AreEqual("{\"Category\":null}",_kit.GetBody().ToJsonString());
			Assert.AreEqual("Changed elsewhere",(string)_kit.Rows.Get(ApiRowTables.Get(typeof(B.AutoNote)),key)!["MainText"]!);
		}

		///<summary>The note and its procedure codes are one save, with what changed alone; without a change of the codes it is the row's.</summary>
		[TestMethod]
		public void AutoNote_WithItsProcedureCodes_IsOneSave() {
			const string PATH="/autonotes/41";
			_kit.Lists.Serve(ApiOperations.CreateAutoNote,call => {
				JsonObject jsonObject=call.Body.DeepClone().AsObject();
				jsonObject["AutoNoteNum"]=41;
				_kit.Lists.Documents[PATH]=jsonObject;
				return jsonObject.DeepClone();
			});
			_kit.Lists.Serve(ApiOperations.UpdateAutoNote,call => {
				foreach(KeyValuePair<string,JsonNode?> keyValuePair in call.Body) {
					_kit.Lists.Documents[PATH][keyValuePair.Key]=keyValuePair.Value?.DeepClone();
				}
				return _kit.Lists.Documents[PATH].DeepClone();
			},call => PATH);
			B.AutoNote autoNote=new B.AutoNote { AutoNoteName="Crown",MainText="Prep" };
			B.AutoNotes.SaveWithProcCodes(autoNote,null,"D2740-D2752","");
			Assert.AreEqual(41,autoNote.AutoNoteNum);
			ProceduresApiKit.AssertJson("{'AutoNoteName':'Crown','Category':null,'MainText':'Prep','ProcCodes':'D2740-D2752'}",_kit.GetBody());
			B.AutoNote autoNoteOld=SetupListsKit.Copy(autoNote);
			autoNote.MainText="Prep and seat";
			B.AutoNotes.SaveWithProcCodes(autoNote,autoNoteOld,"","D2740-D2752");
			ProceduresApiKit.AssertJson("{'MainText':'Prep and seat','ProcCodes':''}",_kit.GetBody());
			CollectionAssert.AreEqual(new[] { "POST /autonotes","GET "+PATH,"PUT "+PATH },_kit.TakeRequests());
			//Someone else changed the codes meanwhile: refused, and nothing is sent.
			_kit.Lists.Documents[PATH]["ProcCodes"]="D2950";
			autoNoteOld=SetupListsKit.Copy(autoNote);
			Assert.ThrowsExactly<ApiPreconditionFailedException>(() => B.AutoNotes.SaveWithProcCodes(autoNote,autoNoteOld,"D2740",""));
			CollectionAssert.AreEqual(new[] { "GET "+PATH },_kit.TakeRequests());
			//A database that does not keep the codes yet: the API's words.
			_kit.Lists.RefusalNext=new FakeSetupListsApi.Refusal(409,"not_available","The practice's database does not keep these yet.");
			Assert.AreEqual("The practice's database does not keep these yet.",
				Assert.ThrowsExactly<ApiException>(() => B.AutoNotes.SaveWithProcCodes(new B.AutoNote { AutoNoteName="Exam",MainText="" },null,"D0150","")).Message);
		}

		[TestMethod]
		public void AutoNotes_Import_OneRequest_TheApiSaysHowManyWereAdded() {
			_kit.Lists.Serve(ApiOperations.ImportAutoNotes,x => new JsonObject { ["AutoNotes"]=2,["AutoNoteControls"]=1 });
			B.TransferableAutoNotes transferableAutoNotes=new B.TransferableAutoNotes(
				new List<B.SerializableAutoNote> { new B.SerializableAutoNote { AutoNoteName="Crown",MainText="[Prompt:\"Shade\"]" },new B.SerializableAutoNote { AutoNoteName="Exam" } },
				new List<B.SerializableAutoNoteControl> { new B.SerializableAutoNoteControl { Descript="Shade",ControlType="Text" },
					new B.SerializableAutoNoteControl { Descript="Tooth",ControlType="Text" } });
			Assert.AreEqual((2,1),B.AutoNotes.Import(transferableAutoNotes));
			JsonObject jsonObjectBody=_kit.GetBody();
			Assert.AreEqual("{\"AutoNoteName\":\"Exam\",\"MainText\":\"\"}",jsonObjectBody["AutoNotes"]![1]!.ToJsonString());
			Assert.AreEqual(2,jsonObjectBody["AutoNoteControls"]!.AsArray().Count,"Every prompt is sent: which are there already is the API's to say.");
		}
		#endregion Rules of a table

		#region A window's refused save
		[TestMethod]
		public void TrySave_Refused_TheRowIsAsLoaded_AndTheTextIsTheApisWords() {
			B.StateAbbr stateAbbr=new B.StateAbbr { StateAbbrNum=5,Description="Washington",Abbr="WA" };
			B.StateAbbr stateAbbrOld=SetupListsKit.Copy(stateAbbr);
			stateAbbr.Abbr="";
			_kit.Lists.Documents.Clear();
			ApiException exRefused=new ApiException("updateStateAbbr",400,"validation_failed","req-1","The request is invalid.");
			Assert.IsFalse(SetupListRefusal.TrySave(() => throw exRefused,stateAbbr,stateAbbrOld,out string refusal));
			Assert.AreEqual("The request is invalid.",refusal);
			Assert.AreEqual("WA",stateAbbr.Abbr);
			Assert.IsTrue(SetupListRefusal.TrySave(() => { },out refusal));
			Assert.AreEqual("",refusal);
			Assert.IsFalse(SetupListRefusal.TrySave(() => throw new ApiConfirmDeclinedException(exRefused),out refusal));
			Assert.AreEqual("",refusal,"The user said No: nothing more is said.");
			Assert.ThrowsExactly<InvalidOperationException>(() => SetupListRefusal.TrySave(() => throw new InvalidOperationException("Not the API's."),out _));
		}

		[TestMethod]
		public void Signals_OfTheRoutedLists_AreTheApis() {
			Assert.IsTrue(SetupListSignals.IsSentByApi(B.InvalidType.Pharmacies));
			B.Signalods.SetInvalid(B.InvalidType.Pharmacies,B.InvalidType.Languages);//no database: a signal of the program's own would fail
			Assert.IsFalse(SetupListSignals.IsSentByApi(B.InvalidType.Defs),"Procedure code imports still add categories themselves.");
			Assert.IsFalse(SetupListSignals.IsSentByApi(B.InvalidType.DisplayFields),"The ortho chart's fields are saved by the program.");
			ApiRouting.FuncIsRoutedOverride=x => false;
			Assert.IsFalse(SetupListSignals.IsSentByApi(B.InvalidType.Pharmacies));
		}
		#endregion A window's refused save

		#region The descriptions written by hand
		[TestMethod]
		public void TablesDescribedHere_AreTheirClasses() {
			//computerpref: columns of removed features (the Suni sensor, the old OpenGL chart) the specification does not have, and that no window changes.
			Dictionary<Type,string[]> dictNotServed=new Dictionary<Type,string[]> {
				{ typeof(B.AutoNote),Array.Empty<string>() },
				{ typeof(B.ComputerPref),new[] { "SensorType","SensorBinned","SensorPort","SensorExposure","GraphicsDoubleBuffering","PreferredPixelFormatNum","RecentApptView",
					"HelpButtonXAdjustment" } },
			};
			foreach(ApiRowTable apiRowTable in new[] { ApiRowTables.Get(typeof(B.AutoNote)),ApiRowTables.Get(typeof(B.ComputerPref)) }) {
				CollectionAssert.AreEquivalent(ApiRowTable.GetDbFields(apiRowTable.TypeRow).Select(x => x.Name).Except(dictNotServed[apiRowTable.TypeRow]).ToList(),
					apiRowTable.Fields.Select(x => x.Column.Name).ToList(),apiRowTable.TableName);
				foreach(ApiRowField apiRowField in apiRowTable.Fields.Where(x => x.Column.ApiRowEnum!=null)) {
					CollectionAssert.AreEquivalent(Enum.GetValues(apiRowField.FieldInfo.FieldType).Cast<object>().Select(x => x+" "+Convert.ToInt64(x)).ToList(),
						apiRowField.Column.ApiRowEnum!.Members.Select(x => x.name+" "+x.value).ToList(),apiRowField.Column.Name);
				}
			}
		}

		[TestMethod]
		public void OperationIds_EachOnce() {
			List<string> listOperationIds=ApiSetupLists.OperationIds.ToList();
			CollectionAssert.AllItemsAreUnique(listOperationIds);
			CollectionAssert.IsSubsetOf(new[] { "createSite","saveAutomation","setQuickPasteNotes","mergeDefinitions","createAutoNote","updateComputerPref","setLanguagePat" },
				listOperationIds);
		}
		#endregion The descriptions written by hand
	}
}
