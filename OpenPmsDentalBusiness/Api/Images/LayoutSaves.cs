// MA-ROUTE-FORMS (docs/specs/api-images-forms.md, 3.12 and 4.6): sheet layouts and eForm layouts through the OpenPMS API, each saved whole: the layout with all its
// fields, an eForm's with their translations. The API writes the revision, the date made, the order and the refresh signals.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json.Nodes;
using OpenPmsDentalBusiness.Api.Rows;

namespace OpenPmsDentalBusiness.Api.ImagesArea {
	///<summary>One sheet designer's save. Keeps the layout as it was loaded, so that what somebody else changed meanwhile is not written over.</summary>
	public sealed class SheetDefWindowSave {
		public const string What="sheet layout";
		private SheetDef _sheetDefLoaded;
		private List<SheetFieldDef> _listSheetFieldDefsLoaded;
		///<summary>The new fields of the last save sent, in the order sent.</summary>
		private List<SheetFieldDef> _listSheetFieldDefsNewSent=new List<SheetFieldDef>();

		///<summary>sheetDef: as it was loaded, with its fields.</summary>
		public SheetDefWindowSave(SheetDef sheetDef) {
			_sheetDefLoaded=sheetDef.Copy();
			_listSheetFieldDefsLoaded=(sheetDef.SheetFieldDefs??new List<SheetFieldDef>()).Select(x => x.Copy()).ToList();
		}

		///<summary>Saves the layout with its fields. Throws ApiException: nothing is stored then, unless the answer was lost, and the designer stays open. Then the layout and
		///its fields are as they are stored. Nothing changed: nothing is sent.</summary>
		public void Save(SheetDef sheetDef) {
			ApiResponse<JsonObject>? apiResponse=ImagesCalls.FinishKept(this,ApiOperations.SaveSheetDef);
			if(apiResponse!=null) {
				TakeKept(sheetDef,apiResponse.Value!);//and what was changed since is saved below
			}
			if(sheetDef.IsNew) {
				_listSheetFieldDefsNewSent=LayoutSaves.GetInSaveOrder(sheetDef.SheetFieldDefs);
				LayoutSaves.AddSheetDef(sheetDef,isCopyWithoutDate:false,saved:this);
				return;
			}
			(JsonObject answer,string eTag)=ImagesCalls.WhileThere(What,() => ImagesCalls.ReadWhole(ApiOperations.GetSheetDefWhole,"SheetDefNum",sheetDef.SheetDefNum));
			SheetDef sheetDefStored=ImagesCalls.ToRow<SheetDef>(answer["SheetDef"],ApiOperations.GetSheetDefWhole,"SheetDef");
			List<SheetFieldDef> listStored=ImagesCalls.ToRows<SheetFieldDef>(answer["Fields"],ApiOperations.GetSheetDefWhole,"Fields");
			if(!IsAsLoaded(sheetDefStored,listStored)) {
				throw SetupLists.SetupListCalls.MakeChangedElsewhere(ApiOperations.SaveSheetDef,What);
			}
			JsonObject jsonObjectSheetDef=ImagesCalls.ToChanges(sheetDef,sheetDefStored);
			List<JsonObject> listFields=new List<JsonObject>();
			foreach(SheetFieldDef sheetFieldDefStored in listStored) {
				SheetFieldDef? sheetFieldDef=sheetDef.SheetFieldDefs.Find(x => x.SheetFieldDefNum==sheetFieldDefStored.SheetFieldDefNum);
				if(sheetFieldDef==null) {
					continue;//deleted
				}
				JsonObject field=ImagesCalls.ToChanges(sheetFieldDef,sheetFieldDefStored);
				field[nameof(SheetFieldDef.SheetFieldDefNum)]=sheetFieldDefStored.SheetFieldDefNum;
				listFields.Add(field);
			}
			_listSheetFieldDefsNewSent=LayoutSaves.GetInSaveOrder(sheetDef.SheetFieldDefs.FindAll(x => !listStored.Exists(y => y.SheetFieldDefNum==x.SheetFieldDefNum)));
			List<JsonObject> listFieldsNew=_listSheetFieldDefsNewSent.Select(ImagesCalls.ToCreate).ToList();
			if(jsonObjectSheetDef.Count==0 && listFieldsNew.Count==0 && listFields.Count==listStored.Count && listFields.All(x => x.Count==1)) {
				return;
			}
			JsonObject body=new JsonObject { ["SheetDefNum"]=sheetDef.SheetDefNum,["SheetDef"]=jsonObjectSheetDef,["Fields"]=ImagesCalls.ToArray(listFields.Concat(listFieldsNew)) };
			JsonObject answerSaved=ImagesCalls.Save<JsonObject>(this,ApiOperations.SaveSheetDef,body,eTag:eTag,what:What).Value!;
			LayoutSaves.TakeSheetDef(sheetDef,answerSaved,ApiOperations.SaveSheetDef);
		}

		///<summary>A save whose answer was lost was done: the designer's new fields get their numbers, and the layout as it is stored is what this window loaded.</summary>
		private void TakeKept(SheetDef sheetDef,JsonObject answer) {
			List<long> listNumsBefore=sheetDef.IsNew ? new List<long>() : _listSheetFieldDefsLoaded.Select(x => x.SheetFieldDefNum).ToList();
			_sheetDefLoaded=ImagesCalls.ToRow<SheetDef>(answer["SheetDef"],ApiOperations.SaveSheetDef,"SheetDef");
			_listSheetFieldDefsLoaded=ImagesCalls.ToRows<SheetFieldDef>(answer["Fields"],ApiOperations.SaveSheetDef,"Fields");
			List<long> listNumsNew=_listSheetFieldDefsLoaded.Select(x => x.SheetFieldDefNum).Except(listNumsBefore).OrderBy(x => x).ToList();
			if(listNumsNew.Count!=_listSheetFieldDefsNewSent.Count) {
				throw ApiRowValues.MakeInvalidAnswer(ApiOperations.SaveSheetDef.OperationId,"Fields");
			}
			for(int i=0;i<listNumsNew.Count;i++) {
				_listSheetFieldDefsNewSent[i].SheetFieldDefNum=listNumsNew[i];
			}
			sheetDef.SheetDefNum=_sheetDefLoaded.SheetDefNum;
			sheetDef.IsNew=false;
		}

		private bool IsAsLoaded(SheetDef sheetDefStored,List<SheetFieldDef> listStored) {
			return ImagesCalls.ToChanges(_sheetDefLoaded,sheetDefStored).Count==0 && listStored.Count==_listSheetFieldDefsLoaded.Count
				&& listStored.All(x => _listSheetFieldDefsLoaded.Exists(y => y.SheetFieldDefNum==x.SheetFieldDefNum && ImagesCalls.ToChanges(y,x).Count==0));
		}
	}

	///<summary>An eForm layout as the API has it, with its translations, for the designer.</summary>
	public sealed class EFormDefRead {
		public EFormDef EFormDef { get; }
		public List<LanguagePat> ListLanguagePats { get; }
		public string ETag { get; }

		public EFormDefRead(EFormDef eFormDef,List<LanguagePat> listLanguagePats,string eTag) {
			EFormDef=eFormDef;
			ListLanguagePats=listLanguagePats;
			ETag=eTag;
		}
	}

	///<summary>One eForm designer's saves, or that of a copy. The designer's new fields have numbers of its own, which are not above 0 (EFormDefDraft).</summary>
	public sealed class EFormDefWindowSave {
		private long _eFormDefNum;
		private string _eTag;
		///<summary>What the designer calls a field that is stored since, by a save whose answer was lost.</summary>
		private readonly Dictionary<long,long> _dictNumsStored=new Dictionary<long,long>();
		private List<long> _listNumsSent=new List<long>();

		///<summary>eFormDefNum, eTag: of the layout as it was read; 0 and "" for a new one.</summary>
		public EFormDefWindowSave(long eFormDefNum,string eTag) {
			_eFormDefNum=eFormDefNum;
			_eTag=eTag;
		}

		///<summary>Saves the layout with its fields in their order and all their translations. Throws ApiException, with nothing stored unless the answer was lost. Then the layout
		///and its fields are as they are stored.</summary>
		public void Save(EFormDef eFormDef,List<LanguagePat> listLanguagePats) {
			ApiResponse<JsonObject>? apiResponse=ImagesCalls.FinishKept(this,ApiOperations.SaveEFormDef);
			if(apiResponse!=null) {
				EFormDefRead eFormDefReadKept=LayoutSaves.ToRead(apiResponse.Value!,apiResponse.ETag,ApiOperations.SaveEFormDef);
				if(eFormDefReadKept.EFormDef.ListEFormFieldDefs.Count!=_listNumsSent.Count) {
					throw ApiRowValues.MakeInvalidAnswer(ApiOperations.SaveEFormDef.OperationId,"Fields");
				}
				for(int i=0;i<_listNumsSent.Count;i++) {
					_dictNumsStored[_listNumsSent[i]]=eFormDefReadKept.EFormDef.ListEFormFieldDefs[i].EFormFieldDefNum;
				}
				_eFormDefNum=eFormDefReadKept.EFormDef.EFormDefNum;
				_eTag=eFormDefReadKept.ETag;
			}
			_listNumsSent=eFormDef.ListEFormFieldDefs.Select(x => x.EFormFieldDefNum).ToList();
			JsonObject body=new JsonObject { ["EFormDef"]=ImagesCalls.ToCreate(eFormDef),
				["Fields"]=ImagesCalls.ToArray(eFormDef.ListEFormFieldDefs.Select(x => LayoutSaves.MakeField(x,listLanguagePats,GetNumStored(x.EFormFieldDefNum)))) };
			if(_eFormDefNum>0) {
				body["EFormDefNum"]=_eFormDefNum;
			}
			JsonObject answer=ImagesCalls.Save<JsonObject>(this,ApiOperations.SaveEFormDef,body,eTag:_eTag,what:LayoutSaves.WhatEFormDef).Value!;
			EFormDef eFormDefStored=LayoutSaves.ToRead(answer,"",ApiOperations.SaveEFormDef).EFormDef;
			foreach(ApiRowField apiRowField in FormTables.EFormDef.Fields) {
				apiRowField.FieldInfo.SetValue(eFormDef,apiRowField.FieldInfo.GetValue(eFormDefStored));
			}
			eFormDef.ListEFormFieldDefs=eFormDefStored.ListEFormFieldDefs;
		}

		private long GetNumStored(long num) {
			return _dictNumsStored.TryGetValue(num,out long numStored) ? numStored : _eFormDefNum>0 ? Math.Max(num,0) : 0;
		}
	}

	public static class LayoutSaves {
		public const string WhatEFormDef="eForm layout";

		#region Sheet layouts
		///<summary>Adds a layout with its fields: a new one, a copy, an imported or a built-in one. isCopyWithoutDate: a copy of one from before layouts had a date, which gets
		///none either, because such layouts print their text a little higher. Then it is as it is stored.</summary>
		public static void AddSheetDef(SheetDef sheetDef,bool isCopyWithoutDate,object? saved=null) {
			JsonObject body=new JsonObject { ["SheetDef"]=ImagesCalls.ToCreate(sheetDef),["Fields"]=ImagesCalls.ToArray(GetInSaveOrder(sheetDef.SheetFieldDefs).Select(ImagesCalls.ToCreate)),
				["RevID"]=sheetDef.RevID };
			if(isCopyWithoutDate) {
				body["IsCopyWithoutDate"]=true;
			}
			TakeSheetDef(sheetDef,ImagesCalls.Save<JsonObject>(saved??sheetDef,ApiOperations.SaveSheetDef,body).Value!,ApiOperations.SaveSheetDef);
		}

		///<summary>New fields in the order the program's own save writes them (SheetFieldDefCrud.Sync sorts them so).</summary>
		internal static List<SheetFieldDef> GetInSaveOrder(List<SheetFieldDef> listSheetFieldDefs) {
			List<SheetFieldDef> listSorted=new List<SheetFieldDef>(listSheetFieldDefs);
			listSorted.Sort((x,y) => x.SheetFieldDefNum.CompareTo(y.SheetFieldDefNum));
			return listSorted;
		}

		internal static void TakeSheetDef(SheetDef sheetDef,JsonObject answer,ApiOperation apiOperation) {
			SheetDef sheetDefStored=ImagesCalls.ToRow<SheetDef>(answer["SheetDef"],apiOperation,"SheetDef");
			foreach(ApiRowField apiRowField in FormTables.SheetDef.Fields) {
				apiRowField.FieldInfo.SetValue(sheetDef,apiRowField.FieldInfo.GetValue(sheetDefStored));
			}
			sheetDef.SheetFieldDefs=ImagesCalls.ToRows<SheetFieldDef>(answer["Fields"],apiOperation,"Fields");
			sheetDef.IsNew=false;
		}

		///<summary>Deletes the layout, unless something uses it: refused then (in_use), with what does in the program's words.</summary>
		public static void DeleteSheetDef(long sheetDefNum) {
			try {
				ImagesCalls.DeleteWhole(ApiOperations.GetSheetDefWhole,ApiOperations.DeleteSheetDef,"SheetDefNum",sheetDefNum,SheetDefWindowSave.What);
			}
			catch(ApiInUseException ex) when(ex.UsedByKinds.Count>0) {
				throw new ApiInUseException(ex.OperationId,ex.RequestId,string.Join("\r\n",ex.UsedByKinds.Select(x => GetTextInUse(x.kind,x.count)).Distinct()),ex.UsedBy,ex.Count) {
					UsedByKinds=ex.UsedByKinds };
			}
		}

		///<summary>SheetDefs.DeleteObject's sentence for the kind of use, with how many; a kind this program does not know is "elsewhere".</summary>
		private static string GetTextInUse(string kind,int count) {
			string text=Lans.g("sheetDefs",kind switch {
				"Referral" => "SheetDef is already in use by referrals. Not allowed to delete.",
				"Automation" => "SheetDef is in use by automation. Not allowed to delete.",
				"Laboratory" => "SheetDef is in use by laboratories. Not allowed to delete.",
				"PracticeDefault" => "SheetDef is in use as a default sheet. Not allowed to delete.",
				"ClinicDefault" => "SheetDef is in use by clinics. Not allowed to delete.",
				"SharedDevice" => "SheetDef is in use by the forms patients are asked to fill out. Not allowed to delete.",
				_ => "SheetDef is in use elsewhere. Not allowed to delete.",
			});
			return count>1 ? text+" ("+count.ToString(CultureInfo.InvariantCulture)+")" : text;
		}

		///<summary>At sign-in, of a user whose dashboard still has a layout of its own from an older version: the first dashboard on it becomes the user's and the layout goes.
		///Returns the dashboard to open, 0 for none.</summary>
		public static long ConvertUserDashboard() {
			JsonObject answer=ImagesCalls.Save<JsonObject>(new object(),ApiOperations.ConvertUserDashboard,null).Value!;
			return answer["SheetDefNum"]==null ? 0 : ImagesCalls.GetKey(answer["SheetDefNum"],ApiOperations.ConvertUserDashboard,"SheetDefNum");
		}
		#endregion Sheet layouts

		#region eForm layouts
		///<summary>Reads the layout with its fields and their translations, as it is to be edited or copied.</summary>
		public static EFormDefRead ReadEFormDef(long eFormDefNum) {
			(JsonObject answer,string eTag)=ImagesCalls.WhileThere(WhatEFormDef,() => ImagesCalls.ReadWhole(ApiOperations.GetEFormDefWhole,"EFormDefNum",eFormDefNum));
			return ToRead(answer,eTag,ApiOperations.GetEFormDefWhole);
		}

		internal static EFormDefRead ToRead(JsonObject answer,string eTag,ApiOperation apiOperation) {
			EFormDef eFormDef=ImagesCalls.ToRow<EFormDef>(answer["EFormDef"],apiOperation,"EFormDef");
			eFormDef.ListEFormFieldDefs=ImagesCalls.ToRows<EFormFieldDef>(answer["Fields"],apiOperation,"Fields");
			List<LanguagePat> listLanguagePats=new List<LanguagePat>();
			JsonArray jsonArrayFields=answer["Fields"]!.AsArray();
			for(int i=0;i<jsonArrayFields.Count;i++) {
				foreach(JsonNode? jsonNode in jsonArrayFields[i]!["Translations"] as JsonArray??new JsonArray()) {
					if(!(jsonNode?["Language"] is JsonValue jsonValueLanguage && jsonValueLanguage.TryGetValue(out string? language) && language!=null
						&& jsonNode["Translation"] is JsonValue jsonValueTranslation && jsonValueTranslation.TryGetValue(out string? translation) && translation!=null))
					{
						throw ApiRowValues.MakeInvalidAnswer(apiOperation.OperationId,"Translations");
					}
					listLanguagePats.Add(new LanguagePat { EFormFieldDefNum=eFormDef.ListEFormFieldDefs[i].EFormFieldDefNum,Language=language,Translation=translation });
				}
			}
			return new EFormDefRead(eFormDef,listLanguagePats,eTag);
		}

		///<summary>num: the field's number as it is stored, 0 for a new one.</summary>
		internal static JsonObject MakeField(EFormFieldDef eFormFieldDef,List<LanguagePat> listLanguagePats,long num) {
			JsonObject field=ImagesCalls.ToCreate(eFormFieldDef);
			if(num>0) {
				field[nameof(EFormFieldDef.EFormFieldDefNum)]=num;
			}
			field["Translations"]=ImagesCalls.ToArray(listLanguagePats.FindAll(x => x.EFormFieldDefNum==eFormFieldDef.EFormFieldDefNum && eFormFieldDef.EFormFieldDefNum!=0)
				.Select(x => new JsonObject { ["Language"]=x.Language,["Translation"]=x.Translation }));
			return field;
		}

		///<summary>Adds several layouts. isOnlyIfNone: none is added when the practice has one already. listFileNames: of imported ones, for the security log, in the same order. A
		///description that is taken gets a number behind it. Returns how many were added; they have their numbers and descriptions then.</summary>
		public static int AddEFormDefs(List<EFormDef> listEFormDefs,bool isOnlyIfNone,List<string>? listFileNames=null) {
			JsonObject body=new JsonObject { ["EFormDefs"]=ImagesCalls.ToArray(listEFormDefs.Select((x,i) => {
				JsonObject item=new JsonObject { ["EFormDef"]=ImagesCalls.ToCreate(x),
					["Fields"]=ImagesCalls.ToArray(x.ListEFormFieldDefs.Select(y => MakeField(y,new List<LanguagePat>(),0))) };
				if(listFileNames!=null) {
					item["FileName"]=listFileNames[i];
				}
				return item;
			})) };
			if(isOnlyIfNone) {
				body["OnlyIfNone"]=true;
			}
			ApiOperation apiOperation=ApiOperations.CreateEFormDefs;
			JsonObject answer=ImagesCalls.Save<JsonObject>(listEFormDefs,apiOperation,body,timeout:TimeSpan.FromMinutes(1)).Value!;
			if(!(answer["Items"] is JsonArray jsonArray) || (jsonArray.Count!=listEFormDefs.Count && !(isOnlyIfNone && jsonArray.Count==0))) {
				throw ApiRowValues.MakeInvalidAnswer(apiOperation.OperationId,"Items");
			}
			for(int i=0;i<jsonArray.Count;i++) {
				listEFormDefs[i].EFormDefNum=ImagesCalls.GetKey(jsonArray[i]!["EFormDefNum"],apiOperation,"EFormDefNum");
				listEFormDefs[i].Description=(string?)jsonArray[i]!["Description"]??listEFormDefs[i].Description;
			}
			return jsonArray.Count;
		}

		public static void DeleteEFormDef(long eFormDefNum) {
			ImagesCalls.DeleteWhole(ApiOperations.GetEFormDefWhole,ApiOperations.DeleteEFormDef,"EFormDefNum",eFormDefNum,WhatEFormDef);
		}
		#endregion eForm layouts
	}

	///<summary>An eForm layout while its designer is open and the area is saved through the API: new fields get numbers of the designer's own, below 0, and translations are kept
	///here, so that nothing is stored before Save and Cancel leaves nothing behind. The field windows reach it through EFormFieldDefs and LanguagePats, as they reach the
	///database otherwise; so there is one at a time, of the one designer that can be open, from Open to Dispose.</summary>
	public sealed class EFormDefDraft:IDisposable {
		private long _numLast;
		private readonly List<LanguagePat> _listLanguagePats;
		///<summary>Null while no designer is open, and while the area is off.</summary>
		public static EFormDefDraft? Current { get; private set; }

		private EFormDefDraft(List<LanguagePat> listLanguagePats) {
			_listLanguagePats=listLanguagePats.Select(x => x.Copy()).ToList();
		}

		public static EFormDefDraft Open(List<LanguagePat> listLanguagePats) {
			if(Current!=null) {
				throw new InvalidOperationException("An eForm layout is being edited already.");
			}
			Current=new EFormDefDraft(listLanguagePats);
			return Current;
		}

		public void Dispose() {
			if(Current==this) {
				Current=null;
			}
		}

		public List<LanguagePat> GetAll() {
			return _listLanguagePats.Select(x => x.Copy()).ToList();
		}

		public long AddField() {
			return --_numLast;
		}

		public List<LanguagePat> GetForField(long eFormFieldDefNum) {
			return GetAll().FindAll(x => x.EFormFieldDefNum==eFormFieldDefNum);
		}

		public string? GetTranslation(long eFormFieldDefNum,string language) {
			return _listLanguagePats.Find(x => x.EFormFieldDefNum==eFormFieldDefNum && x.Language==language)?.Translation;
		}

		///<summary>translation: "" for none.</summary>
		public void SetTranslation(long eFormFieldDefNum,string language,string translation) {
			_listLanguagePats.RemoveAll(x => x.EFormFieldDefNum==eFormFieldDefNum && x.Language==language);
			if(translation!="") {
				_listLanguagePats.Add(new LanguagePat { EFormFieldDefNum=eFormFieldDefNum,Language=language,Translation=translation });
			}
		}

		public void DeleteField(long eFormFieldDefNum) {
			_listLanguagePats.RemoveAll(x => x.EFormFieldDefNum==eFormFieldDefNum);
		}
	}
}
