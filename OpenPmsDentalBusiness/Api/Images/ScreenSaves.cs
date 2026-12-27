// MA-ROUTE-FORMS (docs/specs/api-images-forms.md, 4.3): school screenings through the OpenPMS API: a group with the patients expected at it, one person's screening typed in
// or taken from its sheet, and delete with the sheets.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;
using OpenPmsDentalBusiness.Api.Rows;
using OpenPmsDentalBusiness.Api.SetupLists;

namespace OpenPmsDentalBusiness.Api.ImagesArea {
	public static class ScreenSaves {
		public const string WhatGroup="screening group";
		public const string What="screening";
		private const string _pathGroup="ScreenGroupNum";
		private const string _pathScreen="ScreenNum";

		#region Group
		///<summary>Adds the group, or saves it with the patients expected at it; one taken off the list keeps the screening. Of the group's own fields only what the window
		///changed is sent (ScreenGroups.PutChanges): screenGroupOld is the group as the window showed it, null for a new one. Its patients: what the window added, changed or removed since listScreenPatsOld, the copy from when it opened, is put on top of the list as it is stored now, as
		///ScreenPats.Sync does; so one that another computer added stays, and one that it removed stays away. Then the new patients have their numbers.</summary>
		public static void SaveGroup(ScreenGroup screenGroup,ScreenGroup? screenGroupOld,List<ScreenPat> listScreenPats,List<ScreenPat> listScreenPatsOld) {
			string eTag="";
			JsonObject body=ImagesCalls.ToCreate(screenGroup);
			List<ScreenPat> listStored=new List<ScreenPat>();
			if(screenGroup.ScreenGroupNum>0) {
				JsonObject answerStored;
				(answerStored,eTag)=ImagesCalls.WhileThere(WhatGroup,() => ImagesCalls.ReadWhole(ApiOperations.GetScreenGroupWhole,_pathGroup,screenGroup.ScreenGroupNum));
				listStored=ImagesCalls.ToRows<ScreenPat>(answerStored["Patients"],ApiOperations.GetScreenGroupWhole,"Patients");
				if(screenGroupOld!=null) {
					ScreenGroup screenGroupStored=ImagesCalls.ToRow<ScreenGroup>(answerStored,ApiOperations.GetScreenGroupWhole,"the group");
					body=ImagesCalls.ToChanges(ScreenGroups.PutChanges(screenGroupStored,screenGroup,screenGroupOld),screenGroupStored);
				}
				body[_pathGroup]=screenGroup.ScreenGroupNum;
			}
			List<ScreenPat> listNew=listScreenPats.FindAll(x => x.ScreenPatNum==0);
			body["Patients"]=ImagesCalls.ToArray(MergePatients(listStored,listScreenPats,listScreenPatsOld)
				.Concat(listNew.Where(x => !listStored.Exists(y => y.PatNum==x.PatNum)).Select(ToSent)));
			JsonObject answer=ImagesCalls.Save<JsonObject>(screenGroup,ApiOperations.SaveScreenGroup,body,eTag:eTag,what:WhatGroup).Value!;
			screenGroup.ScreenGroupNum=ImagesCalls.GetKey(answer[_pathGroup],ApiOperations.SaveScreenGroup,_pathGroup);
			TakeNumbers(listNew,ImagesCalls.ToRows<ScreenPat>(answer["Patients"],ApiOperations.SaveScreenGroup,"Patients"));
		}

		///<summary>The stored patients without those that the window removed, each with what the window changed of it.</summary>
		private static IEnumerable<JsonObject> MergePatients(List<ScreenPat> listStored,List<ScreenPat> listScreenPats,List<ScreenPat> listScreenPatsOld) {
			foreach(ScreenPat screenPatStored in listStored) {
				ScreenPat? screenPat=listScreenPats.Find(x => x.ScreenPatNum==screenPatStored.ScreenPatNum);
				ScreenPat? screenPatOld=listScreenPatsOld.Find(x => x.ScreenPatNum==screenPatStored.ScreenPatNum);
				if(screenPat==null && screenPatOld!=null) {
					continue;
				}
				JsonObject sent=ToSent(screenPatStored);
				if(screenPat!=null && screenPatOld!=null) {
					foreach(KeyValuePair<string,JsonNode?> keyValuePair in ImagesCalls.ToChanges(screenPat,screenPatOld)) {
						sent[keyValuePair.Key]=keyValuePair.Value?.DeepClone();
					}
				}
				yield return sent;
			}
		}

		///<summary>Adds a patient to a group that exists, leaving the rest of it as it is stored.</summary>
		public static void AddPatient(ScreenPat screenPat) {
			(JsonObject answer,string eTag)=ImagesCalls.WhileThere(WhatGroup,() => ImagesCalls.ReadWhole(ApiOperations.GetScreenGroupWhole,_pathGroup,screenPat.ScreenGroupNum));
			List<ScreenPat> listScreenPats=ImagesCalls.ToRows<ScreenPat>(answer["Patients"],ApiOperations.GetScreenGroupWhole,"Patients");
			JsonObject body=new JsonObject { [_pathGroup]=screenPat.ScreenGroupNum,["Patients"]=ImagesCalls.ToArray(listScreenPats.Append(screenPat).Select(ToSent)) };
			JsonObject answerSaved=ImagesCalls.Save<JsonObject>(screenPat,ApiOperations.SaveScreenGroup,body,eTag:eTag,what:WhatGroup).Value!;
			TakeNumbers(new List<ScreenPat> { screenPat },ImagesCalls.ToRows<ScreenPat>(answerSaved["Patients"],ApiOperations.SaveScreenGroup,"Patients"));
		}

		private static JsonObject ToSent(ScreenPat screenPat) {
			JsonObject jsonObject=ImagesCalls.ToCreate(screenPat);
			if(screenPat.ScreenPatNum>0) {
				jsonObject[nameof(ScreenPat.ScreenPatNum)]=screenPat.ScreenPatNum;
			}
			return jsonObject;
		}

		///<summary>A patient is in a group once.</summary>
		private static void TakeNumbers(List<ScreenPat> listScreenPats,List<ScreenPat> listStored) {
			foreach(ScreenPat screenPat in listScreenPats.Where(x => x.ScreenPatNum==0)) {
				screenPat.ScreenPatNum=listStored.Find(x => x.PatNum==screenPat.PatNum)?.ScreenPatNum
					??throw ApiRowValues.MakeInvalidAnswer(ApiOperations.SaveScreenGroup.OperationId,"Patients");
			}
		}

		///<summary>Deletes the group with its patients, its screenings and their sheets.</summary>
		public static void DeleteGroup(long screenGroupNum) {
			ImagesCalls.DeleteWhole(ApiOperations.GetScreenGroupWhole,ApiOperations.DeleteScreenGroup,_pathGroup,screenGroupNum,WhatGroup);
		}
		#endregion Group

		#region One person's screening
		public static void Add(Screen screen) {
			ApiOperation apiOperation=ApiOperations.CreateScreen;
			screen.ScreenNum=ImagesCalls.GetKey(ImagesCalls.Save<JsonObject>(screen,apiOperation,ImagesCalls.ToCreate(screen)).Value![_pathScreen],apiOperation,_pathScreen);
		}

		///<summary>Saves what differs from the stored screening. The last save wins, as always here. screenOpened: the screening as the window opened with it: a birth date that the stored one is
		///without goes with the save only when the person changed it.</summary>
		public static void Update(Screen screen,Screen? screenOpened=null) {
			(JsonObject answer,string eTag)=ImagesCalls.WhileThere(What,() => ImagesCalls.ReadWhole(ApiOperations.GetScreen,_pathScreen,screen.ScreenNum));
			JsonObject body=ImagesCalls.ToChanges(screen,ImagesCalls.ToRow<Screen>(answer,ApiOperations.GetScreen,"Screen"));
			foreach(ApiRowField apiRowField in FormTables.Get<Screen>().Fields.Where(x => ApiLeftOut.IsLeftOut(x,answer))) {
				if(ApiLeftOut.IsChangedByUser(apiRowField,screen,screenOpened)) {
					body[apiRowField.Column.Name]=ApiRowValues.ToSend(FormTables.Get<Screen>(),apiRowField,screen);
				}
				else {
					body.Remove(apiRowField.Column.Name);
				}
			}
			body.Remove(nameof(Screen.ScreenGroupNum));//a screening stays in its group
			if(body.Count>0) {
				ImagesCalls.Save<JsonObject>(screen,ApiOperations.UpdateScreen,body,ImagesCalls.Path(_pathScreen,screen.ScreenNum),eTag,What);
			}
		}

		public static void Delete(long screenNum) {
			ImagesCalls.DeleteWhole(ApiOperations.GetScreen,ApiOperations.DeleteScreen,_pathScreen,screenNum,What);
		}

		///<summary>The screening of a saved sheet: added when the sheet has none, else brought up to date. screenPatNum: the person on the group's list, 0 for somebody who is not
		///on it.</summary>
		public static Screen SaveFromSheet(long sheetNum,long screenPatNum) {
			ApiOperation apiOperation=ApiOperations.SaveScreenFromSheet;
			JsonObject body=new JsonObject { ["SheetNum"]=sheetNum,["ScreenPatNum"]=SetupListCalls.ToKey(screenPatNum) };
			return ImagesCalls.ToRow<Screen>(ImagesCalls.Save<JsonObject>(new object(),apiOperation,body).Value,apiOperation,"Screen");
		}
		#endregion One person's screening
	}
}
