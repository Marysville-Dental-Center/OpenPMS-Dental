// HALF-FILLED (docs/port-notes/TYPED-TEXT.md): lists in memory that another computer's change has just emptied, while the server is away: whoever needs one of them next gets no answer. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;

namespace OpenPmsApi.Tests {
	///<summary>From now on these lists are read through the API, which does not answer, or refuses them; every other list and screen is read as before. Until it is disposed.</summary>
	internal sealed class ListsAway:IDisposable {
		private readonly Func<ApiArea,bool>? _funcIsReadRoutedWas=ApiRouting.FuncIsReadRoutedOverride;
		private readonly ListsInMemory? _listsWas=ApiLists.ListsOverride;
		private readonly InvalidType _invalidType;

		public ListsAway(InvalidType invalidType,params string[] arrayNames):this(503,invalidType,arrayNames) { }

		///<param name="status">Of what the API says: 503 for no answer, 403 for a refusal.</param>
		///<param name="invalidType">Whose lists are emptied.</param>
		///<param name="arrayNames">Those of them that do not come any more.</param>
		public ListsAway(int status,InvalidType invalidType,params string[] arrayNames) {
			_invalidType=invalidType;
			ListsStandIn listsStandIn=new ListsStandIn();
			foreach(string name in arrayNames) {
				listsStandIn.Add(name,false,name.ToLowerInvariant()+".*");
			}
			listsStandIn.FuncAnswer=x => throw new ApiException("getReferenceData",status,"","","The list is not given.");
			ApiLists.ListsOverride=new ListsInMemory(listsStandIn,() => null);
			ApiRouting.FuncIsReadRoutedOverride=x => x==ApiArea.ReferenceData || _funcIsReadRoutedWas?.Invoke(x)==true;
			Cache.ClearCaches(invalidType);
		}

		public void Dispose() {
			ApiRouting.FuncIsReadRoutedOverride=_funcIsReadRoutedWas;
			ApiLists.ListsOverride=_listsWas;
			Cache.ClearCaches(_invalidType);//its next use reads them again
		}
	}
}
