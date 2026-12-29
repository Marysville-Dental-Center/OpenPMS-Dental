// READS-RD6 (docs/port-notes/READS-RD6.md, part 1): the open Account, without its window. A long account comes in pages: the newest entries are drawn at once, and the older ones are read after that and put
// before them (ApiPagedScreen).
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using CodeBase;

namespace OpenPmsDentalBusiness.Api.AccountArea {
	///<summary>All methods are called on the window's thread, and it calls the window there.</summary>
	public sealed class AccountModuleScreen:ApiPagedScreen<AccountModuleQuestion,AccountModuleData> {
		///<param name="actionDraw">Draws an answer, which may be the newest part of a long account (AccountModuleData.IsOlderLeft).</param>
		///<param name="actionOlder">Every older entry, and every older row of the communication log, was put before those that are drawn.</param>
		///<param name="actionState">As of ApiScreen.</param>
		public AccountModuleScreen(ApiScreenSurroundings apiScreenSurroundings,Action<AccountModuleData> actionDraw,Action<AccountModuleData> actionOlder,Action<ScreenLoadState,Exception?> actionState)
			:base(apiScreenSurroundings,"The Account module",(x,y) => new AccountModuleData(x,y),actionDraw,actionOlder,actionState)
		{
		}
	}
}
