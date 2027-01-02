// MA-ROUTE-1 (docs/specs/api-setup-lists-1.md, sections 3.1, 3.12 and 5.2): definitions through the OpenPMS API: add, edit, hide, delete, order and merge,
// and the links of a record to definitions. The API applies the rules of each category, writes the log lines and sends the signals, that of the
// preferences it moves too.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Text.Json.Nodes;
using OpenPmsDentalBusiness.Api.Rows;

namespace OpenPmsDentalBusiness.Api.SetupLists {
	public static class ApiDefinitions {
		///<summary>What the API asks before it hides, changes, deletes or merges a definition (Reason, 5.2). The windows ask in the program's words.</summary>
		public const string ReasonDefinitionInUse="definition_in_use";
		public const string ReasonBillingTypeInUse="billing_type_in_use";
		public const string ReasonAutoNotesUncategorized="auto_notes_uncategorized";
		public const string ReasonTaskAttachmentCategory="task_attachment_category";
		private const string CODE_NOT_ALLOWED_FOR_CATEGORY="not_allowed_for_category";
		private const string CODE_LAST_ONE="last_one";

		///<summary>Adds the definition, last in its category. Its key and place are put into it.</summary>
		public static long Create(Def def) {
			DefCreate defCreate=new DefCreate {
				Category=def.Category.ToString(),
				ItemName=def.ItemName??"",
				ItemValue=def.ItemValue??"",
				ItemColor=def.ItemColor.ToArgb(),
				IsHidden=def.IsHidden,
				Supp=def.Supp??"",
			};
			ApiDef apiDef=SetupListCalls.Save(new SetupListSave<ApiDef>(def,SetupListCalls.ToText(defCreate),"definition",ApiOperations.CreateDefinition,x => defCreate))!
				.Value!;
			def.DefNum=apiDef.DefNum??0;
			def.ItemOrder=apiDef.ItemOrder??def.ItemOrder;
			return def.DefNum;
		}

		///<summary>Saves what differs from the definition as the window loaded it, and is logged by the API also when nothing does. Its place is SetOrder's. funcConfirm answers the API's questions (Reason).
		///</summary>
		public static void Update(Def def,Def defOld,Func<string,bool>? funcConfirm) {
			if(def.DefNum!=defOld.DefNum || def.Category!=defOld.Category) {
				throw new ArgumentException("Def: the old row is another row.",nameof(defOld));
			}
			DefUpdate defUpdate=new DefUpdate {
				ItemName=(def.ItemName??"")==(defOld.ItemName??"") ? null : def.ItemName??"",
				ItemValue=(def.ItemValue??"")==(defOld.ItemValue??"") ? null : def.ItemValue??"",
				ItemColor=def.ItemColor.ToArgb()==defOld.ItemColor.ToArgb() ? (int?)null : def.ItemColor.ToArgb(),
				IsHidden=def.IsHidden==defOld.IsHidden ? (bool?)null : def.IsHidden,
				Supp=(def.Supp??"")==(defOld.Supp??"") ? null : def.Supp??"",
			};
			bool isUnchanged=defUpdate.ItemName==null && defUpdate.ItemValue==null && defUpdate.ItemColor==null && defUpdate.IsHidden==null && defUpdate.Supp==null;
			if(isUnchanged) {//OK is logged all the same: a field as it is, the one that every category takes
				defUpdate.ItemColor=def.ItemColor.ToArgb();
			}
			SetupListCalls.Save(new SetupListSave<ApiDef>(def,System.Text.Json.JsonSerializer.Serialize(defUpdate,ApiJson.Options),"definition",
				ApiOperations.UpdateDefinition,
				x => System.Text.Json.JsonSerializer.SerializeToNode(defUpdate,ApiJson.Options)!.AsObject())//the changed fields alone
			{
				OperationRead=ApiOperations.GetDefinition,
				PathValues=SetupListCalls.Path("DefNum",def.DefNum),
				FuncIsAsWanted=x => !isUnchanged && IsSame(x,def),
				FuncIsAsLoaded=x => IsSame(x,defOld),
				FuncConfirm=funcConfirm,
			});
		}

		private static bool IsSame(ApiDef apiDef,Def def) {
			return (apiDef.ItemName??"")==(def.ItemName??"") && (apiDef.ItemValue??"")==(def.ItemValue??"") && (apiDef.ItemColor??0)==def.ItemColor.ToArgb()
				&& (apiDef.IsHidden??false)==def.IsHidden && (apiDef.Supp??"")==(def.Supp??"");
		}

		///<summary>Hides the definition, by the rules of its category.</summary>
		public static void Hide(Def def,Func<string,bool>? funcConfirm) {
			SetupListCalls.SendAsking<ApiDef>(def,() => new ApiCall(ApiOperations.HideDefinition) { PathValues=SetupListCalls.Path("DefNum",def.DefNum) },null,"hide",
				funcConfirm);
			def.IsHidden=true;
		}

		///<summary>Deletes the definition. A refusal is the program's own message (ApplicationException), as the direct code's.</summary>
		public static void Delete(Def def,Func<string,bool>? funcConfirm) {
			try {
				SetupListCalls.Delete(ApiOperations.GetDefinition,ApiOperations.DeleteDefinition,"DefNum",def.DefNum,funcConfirm);
			}
			catch(ApiInUseException) {
				throw new ApplicationException(Lans.g("Defs","Def is in use.  Not allowed to delete."));
			}
			catch(ApiException ex) when(ex.Code==CODE_LAST_ONE) {
				throw new ApplicationException(Lans.g("FormDefEdit","Cannot delete the last definition from this category."));
			}
			catch(ApiException ex) when(ex.Code==CODE_NOT_ALLOWED_FOR_CATEGORY) {
				throw new ApplicationException("NOT Allowed to delete this type of def.");
			}
		}

		///<summary>Every definition of the category, hidden ones too, in its new order. isEachLogged: a line for each of them, not only for those that move.</summary>
		public static void SetOrder(DefCat defCat,List<long> listDefNums,bool isEachLogged=false) {
			SetupListCalls.Send<ApiEmpty>(new ApiCall(ApiOperations.SetDefinitionOrder) { Body=new SetDefinitionOrderRequest { Category=defCat.ToString(),
				DefNums=listDefNums,LogEach=isEachLogged ? true : (bool?)null } });
		}

		///<summary>Everything that names the one billing type or image category names the other, and it is hidden: the folders shown for claims with it, all
		///log lines and signals too.</summary>
		public static void Merge(long defNumFrom,long defNumInto,Func<string,bool>? funcConfirm) {
			MergeDefinitionsRequest mergeDefinitionsRequest=new MergeDefinitionsRequest { DefNumFrom=defNumFrom,DefNumInto=defNumInto,
				ETags=Rows.ShownRecords.GetETags<Def>(ApiOperations.MergeDefinitions,"definition",new[] { defNumFrom,defNumInto }) };
			SetupListCalls.SendAsking<ApiEmpty>(new object(),() => new ApiCall(ApiOperations.MergeDefinitions),mergeDefinitionsRequest,
				SetupListCalls.ToText(mergeDefinitionsRequest),funcConfirm);
		}

		///<summary>The record's links of the type become exactly these.
		///listDefNumsShown: those that the window showed. funcReadStored: those that are stored now. What was added and taken out in the window comes to them (ChangedWhole); a patient has one specialty, which is
		///replaced.</summary>
		public static void SetLinks(DefLinkType defLinkType,long fKey,List<long> listDefNums,List<long> listDefNumsShown,Func<IEnumerable<long>> funcReadStored) {
			JsonObject ToBody(IEnumerable<long> enumerableDefNums) {
				return new JsonObject { [nameof(SetDefLinksRequest.LinkType)]=defLinkType.ToString(),[nameof(SetDefLinksRequest.FKey)]=fKey,
					[nameof(SetDefLinksRequest.DefNums)]=new JsonArray(enumerableDefNums.Where(x => x>0).Distinct().Select(x => (JsonNode?)JsonValue.Create(x)).ToArray()) };
			}
			void Send(JsonObject jsonObjectBody) {
				SetupListCalls.Send<SetDefLinksResponse>(new ApiCall(ApiOperations.SetDefLinks) { Body=jsonObjectBody });
			}
			if(defLinkType==DefLinkType.Patient) {
				Send(ToBody(listDefNums));
				return;
			}
			ChangedWhole.Save(ApiOperations.SetDefLinks,"list",ToBody(listDefNums),ToBody(listDefNumsShown),() => ToBody(funcReadStored()),Send);
		}
	}
}
