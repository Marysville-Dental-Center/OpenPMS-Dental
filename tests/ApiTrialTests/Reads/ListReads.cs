// READS-G10: the lists in memory (docs/port-notes/READS-L1.md, READS-L2-L4.md): each cache filled from the database and from the OpenPMS API, row by row.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Rows;

namespace ApiTrialTests.Reads {
	public static class ListReads {
		private const BindingFlags STATIC=BindingFlags.Static|BindingFlags.NonPublic|BindingFlags.Public;

		///<summary>PrefsOfJobs is part of the cache of the preferences.</summary>
		public static IEnumerable<ApiReferenceList> Lists => ApiReferenceLists.All.Where(x => x.Name!=ListsInMemory.PREFS_OF_JOBS);

		public static IEnumerable<ReadTrial> Get() {
			//One read for each, so that each has its line in the report. The lines behind them are those of the caches: Cache, CacheAbs, Prefs and WikiPages ask ApiLists.GetIfOn.
			foreach(ApiReferenceList apiReferenceList in Lists) {
				yield return new ReadTrial("List "+apiReferenceList.Name) { IsMeasuredCold=true,Operations=new[] { ApiOperations.GetReferenceData },
					Cases=x => new[] { new ReadCase("all rows",() => Read(apiReferenceList)) { Rules=GetRules(apiReferenceList) } },AsShown=x => Show(apiReferenceList.Name,x) };
			}
			yield return new ReadTrial("Lists, all at once") { IsMeasuredCold=true,Covers=new[] { "ApiLists.GetIfOn" },Operations=new[] { ApiOperations.GetReferenceData },
				Cases=x => new[] { new ReadCase("the caches filled",() => FillAll(),() => {
					ApiLists.GetIfOn()!.Load(Lists.Select(y => y.Name),isAgain:true,isBackground:false);//one call, as at the start of the program
					return FillAll();
				}) } };
			//What the program asks at its start (ApiLists.LoadForUserSoon), and after an event (ReferenceDataFollower): one call each. Its rows are read from the answer when a list is first used.
			yield return MakeTimed("Time only: Lists, the program's start with nothing held",Lists,isCold:true);
			yield return MakeTimed("Time only: Lists, the program's start with every list held and unchanged",Lists,isCold:false);
			yield return MakeTimed("Time only: Lists, after an event of the definitions",GetTogether(nameof(Defs)),isCold:false);
			yield return MakeTimed("Time only: Lists, after an event of the preferences",GetTogether(nameof(Prefs)),isCold:false);
		}

		///<summary>The lists that an event concerns when it concerns this one.</summary>
		private static IEnumerable<ApiReferenceList> GetTogether(string name) {
			return Lists.Where(x => x.Events.Intersect(ApiReferenceLists.Get(name).Events).Any());
		}

		///<summary>isCold: nothing is held; else the versions of all these lists are sent. The program's own way reads their tables.</summary>
		private static ReadTrial MakeTimed(string name,IEnumerable<ApiReferenceList> enumerableLists,bool isCold) {
			ApiReferenceList[] arrayLists=enumerableLists.ToArray();
			return new ReadTrial(name) { IsOnlyTimed=true,IsMeasuredCold=isCold,Operations=new[] { ApiOperations.GetReferenceData },
				Cases=x => new[] { new ReadCase(arrayLists.Length+" lists",() => arrayLists.Count(y => ReadRows(y,isAnew:true)!=null)>0,() => {
					ApiLists.GetIfOn()!.Load(arrayLists.Select(y => y.Name),isAgain:false,isBackground:false);
					return true;
				}) } };
		}

		///<summary>The names of the lists whose caches then have something in them.</summary>
		private static List<string> FillAll() {
			return Lists.Where(x => ReadRows(x,isAnew:false)!=null).Select(x => x.Name).ToList();
		}

		///<summary>What the list comes without: the columns of its table that the specification does not serve, and the preferences and settings that it withholds.</summary>
		private static ReadRules GetRules(ApiReferenceList apiReferenceList) {
			//The cache of the preferences has those of the jobs too, which the API answers as a list of their own.
			List<string> listRowsLeftOut=apiReferenceList.RowsLeftOut.Where(x => apiReferenceList.Name!=nameof(Prefs) || !ApiReferenceLists.Get(ListsInMemory.PREFS_OF_JOBS).OnlyRows.Contains(x)).ToList();
			ReadRules readRules=new ReadRules { ColumnsLeftOut=apiReferenceList.Table.NotServed.Keys.ToList(),RowsLeftOut=listRowsLeftOut,
				OrderColumns={ [ReadResult.NAME]=string.Join(",",apiReferenceList.Order) },
				ColumnsLeftOutBy=apiReferenceList.Name==nameof(ProgramProperties) ? new Dictionary<string,string> { [nameof(ProgramProperty.PropertyValue)]=nameof(ProgramProperty.IsMasked)+","+nameof(ProgramProperty.IsHighSecurity) } : new Dictionary<string,string>(),
				//No order named: neither the program's question nor the API's has one. The permissions are looked up by group and kind, and their key in the API is no column; the settings are looked up by their key.
				TablesWithoutOrder=apiReferenceList.Order.Count==0 || apiReferenceList.Name==nameof(GroupPermissions) || apiReferenceList.Name==nameof(ForkSettings) ? new[] { ReadResult.NAME } : Array.Empty<string>(),
				ColumnOfRowsLeftOut=apiReferenceList.Name==nameof(Prefs) || apiReferenceList.Name==nameof(ClinicPrefs) ? nameof(Pref.PrefName) : apiReferenceList.Name==nameof(ForkSettings) ? nameof(ForkSetting.SettingKey) : "" };
			if(apiReferenceList.Name==nameof(ForkSettings)) {//these two come without their numbers
				readRules.Keys[ReadResult.NAME]=nameof(ForkSetting.SettingKey);
			}
			else if(apiReferenceList.Name==nameof(GroupPermissions)) {
				readRules.Keys[ReadResult.NAME]="UserGroupNum,PermType,FKey,NewerDate,NewerDays";
			}
			return readRules;
		}

		///<summary>The credentials that Open Dental's table does not mark, by name: another one that comes masked, or one of these that does not, is a difference.</summary>
		private static readonly string[] _arrayCredentialsNotMarked=new[] { "Key From CallFire","API Key","API Secret","AuthKey","EdgeExpressXWebAuthKey","PaySimple API Key","Client Secret","Bamboo Client Key",
			"Dropbox API Token","Patient Portal Payments Token","Enter your API Token","Enter your API Token (required)","Enter your DemandForce license key (required)" };

		///<summary>Whether the API leaves out the value of this setting of a program link, but for one that is masked in the table.</summary>
		public static bool IsCredential(string? propertyDesc,bool isHighSecurity) {
			return isHighSecurity || _arrayCredentialsNotMarked.Contains(propertyDesc);
		}

		///<summary>What the specification's "Rows" says of a list: the program's own way reads for every user what only some may have, or need.</summary>
		private static void Show(string name,ReadShown readShown) {
			ReadTable readTable=readShown.Result.Get(ReadResult.NAME);
			switch(name) {
				case nameof(GroupPermissions):
					if(!Security.IsAuthorized(EnumPermType.SecurityAdmin,suppressMessage:true)) {
						HashSet<string> hashSetGroups=new HashSet<string>(UserGroupAttaches.GetForUser(readShown.User.UserNum).Select(x => ReadResult.ToText(x.UserGroupNum)!));
						readTable.RemoveWhere(x => !hashSetGroups.Contains(readTable.Get(x,nameof(GroupPermission.UserGroupNum))!));
					}
					break;
				case nameof(ProgramProperties)://a credential's value is left out, and IsMasked says so, also where the row is not marked as one
					foreach(string?[] row in readTable.Rows.Where(x => IsCredential(readTable.Get(x,nameof(ProgramProperty.PropertyDesc)),readTable.Get(x,nameof(ProgramProperty.IsHighSecurity))==ReadResult.ToText(true)))) {
						row[readTable.GetPosition(nameof(ProgramProperty.IsMasked))]=ReadResult.ToText(true);
					}
					break;
				case nameof(UserOdPrefs):
					readTable.RemoveWhere(x => readTable.Get(x,nameof(UserOdPref.UserNum))!=ReadResult.ToText(readShown.User.UserNum));
					break;
				case nameof(Lans):
					if(IsEnglish(PrefC.GetString(PrefName.LanguageAndRegion))) {//nothing is translated then
						readTable.RemoveWhere(x => true);
					}
					break;
				case nameof(Prefs):
					foreach(string?[] row in readTable.Rows.Where(x => readTable.Get(x,nameof(Pref.PrefName))==nameof(PrefName.DistributorKey))) {//a yes or no, never the stored text
						row[readTable.GetPosition(nameof(Pref.ValueString))]=ToYesNo(readTable.Get(row,nameof(Pref.ValueString))??"");
						row[readTable.GetPosition(nameof(Pref.Comments))]="";
					}
					break;
			}
		}

		public static bool IsEnglish(string languageAndRegion) {
			return languageAndRegion=="" || languageAndRegion=="en-US";
		}

		public static string ToYesNo(string value) {
			return value.Trim()=="" || value=="0" || value.Equals("false",StringComparison.OrdinalIgnoreCase) ? "0" : "1";
		}

		///<summary>An array of the table's own class, so that a list without rows has its columns too.</summary>
		private static Array Read(ApiReferenceList apiReferenceList) {
			List<TableBase> listRows=ReadRows(apiReferenceList,isAnew:true)??throw new InvalidOperationException("The cache of "+apiReferenceList.Name+" is empty after it was filled.");
			Array arrayRows=Array.CreateInstance(apiReferenceList.Table.TypeRow,listRows.Count);
			for(int i=0;i<listRows.Count;i++) {
				arrayRows.SetValue(listRows[i],i);
			}
			return arrayRows;
		}

		///<summary>The rows as the cache holds them.</summary>
		private static List<TableBase>? ReadRows(ApiReferenceList apiReferenceList,bool isAnew) {
			Type type=typeof(Cache).Assembly.GetType("OpenPmsDentalBusiness."+apiReferenceList.Name,throwOnError:true)!;
			if(apiReferenceList.Name==nameof(WikiPages)) {//the master page alone is kept, in no cache of the others' kind
				if(isAnew) {
					WikiPages.ClearCache();
				}
				return WikiPages.WikiPageMaster is WikiPage wikiPage ? new List<TableBase> { wikiPage } : new List<TableBase>();
			}
			IRowsCache iRowsCache=type.GetFields(STATIC).Where(x => typeof(IRowsCache).IsAssignableFrom(x.FieldType)).Select(x => (IRowsCache)x.GetValue(null)!)
				.Single(x => x.TypeRow==apiReferenceList.Table.TypeRow);
			try {
				iRowsCache.GetType().GetMethod("GetTableFromCache")!.Invoke(iRowsCache,new object[] { isAnew });
			}
			catch(TargetInvocationException ex) when(ex.InnerException!=null) {
				System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(ex.InnerException).Throw();
			}
			return iRowsCache.GetRowsKept();
		}
	}
}
