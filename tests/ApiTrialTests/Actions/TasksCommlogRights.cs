// What the windows of tasks and commlogs ask before a save. Whoever lacks it sends the save all the same, and the API has to refuse it.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using OpenPmsDentalBusiness;

namespace ApiTrialTests.Actions {
	///<summary>A permission that the windows ask before these actions, for a row of so many days ago.</summary>
	internal sealed class AskedRight {
		private readonly EnumPermType _permission;
		private readonly int _daysAgo;
		private readonly string[] _arrayNames;

		public AskedRight(EnumPermType permission,int daysAgo,params string[] arrayNames) {
			_permission=permission;
			_daysAgo=daysAgo;
			_arrayNames=arrayNames;
		}

		///<summary>The actions, each with what its window asks: by these lists; else Setup for what only the administrator does, and the module's permission (None when no module is needed)
		///for the others. A name that no action has, and an action that has a permission already, are mistakes of the list. None in a list: the program asks for no permission.</summary>
		public static TrialAction[] Give(IEnumerable<TrialAction> enumerableActions,AskedRight[] arrayAskedRights,EnumPermType permissionOfModule) {
			TrialAction[] arrayActions=enumerableActions.ToArray();
			HashSet<TrialAction> hashSetListed=new HashSet<TrialAction>();
			foreach(AskedRight askedRight in arrayAskedRights) {
				foreach(string name in askedRight._arrayNames) {
					TrialAction trialAction=arrayActions.SingleOrDefault(x => x.Name==name)??throw new InvalidOperationException("No action is called '"+name+"'.");
					if(trialAction.Permission!=EnumPermType.None) {
						throw new InvalidOperationException("'"+name+"' has a permission already.");
					}
					trialAction.Permission=askedRight._permission;
					trialAction.DaysAgo=askedRight._daysAgo;
					hashSetListed.Add(trialAction);
				}
			}
			foreach(TrialAction trialAction in arrayActions.Where(x => x.Permission==EnumPermType.None && !hashSetListed.Contains(x))) {
				trialAction.Permission=trialAction.User==TrialUser.Administrator ? EnumPermType.Setup : permissionOfModule;
			}
			return arrayActions;
		}

		public static TrialRace[] Give(IEnumerable<TrialRace> enumerableRaces,EnumPermType permissionOfModule) {
			TrialRace[] arrayRaces=enumerableRaces.ToArray();
			foreach(TrialRace trialRace in arrayRaces.Where(x => x.Permission==EnumPermType.None)) {
				trialRace.Permission=permissionOfModule;
			}
			return arrayRaces;
		}
	}

	internal static class TasksCommlogRights {
		public static readonly AskedRight[] All=new[] {
			new AskedRight(EnumPermType.CommlogCreate,0,
				"A commlog is written",
				"A commlog is written with the time it ended",
				"A commlog is signed",
				"A commlog is given up",
				"A commlog is saved by itself, and then with Save",
				"A commlog is saved by itself, and then given up",
				"A commlog is written for three patients of the recall list"),
			new AskedRight(EnumPermType.CommlogEdit,1,
				"A commlog is changed",
				"A commlog is opened, and saved as it was",
				"A signed commlog is changed",
				"A commlog is deleted",
				"A commlog somebody else changed meanwhile is saved"),
			new AskedRight(EnumPermType.TaskEdit,0,
				"The text of a task is changed",
				"A task on an appointment that is gone is changed",
				"The attachment of a task is changed",
				"The attachment of a task is deleted",
				"An attached document gets another description"),
			new AskedRight(EnumPermType.TaskDelete,0,
				"A task is deleted in its window",
				"A task with an attached document is deleted",
				"A note of a task is deleted",
				"A task is deleted in its list"),
			new AskedRight(EnumPermType.TaskNoteEdit,0,
				"A note of a task is changed",
				"A note somebody else changed meanwhile is saved"),
			new AskedRight(EnumPermType.TaskListCreate,0,
				"A task list is added below another",
				"A task list is added at the top"),
			new AskedRight(EnumPermType.CommlogEdit,0,
				"An old commlog is changed",
				"An old commlog is deleted"),
			new AskedRight(EnumPermType.SecurityAdmin,0,
				"A user subscribes to alerts",
				"A user ends the subscription to alerts",
				"The alert subscriptions somebody else changed meanwhile are saved",
				"The recall reminders of a day are undone"),
			new AskedRight(EnumPermType.Backup,0,
				"The history of tasks is deleted up to a date"),
			//Its entries ask no permission of commlogs: Edit Referral asks this one before it opens one (owner, 2026-12-26).
			new AskedRight(EnumPermType.ReferralEdit,0,
				"A commlog of a referral source is written",
				"A commlog of a referral source is changed and hidden",
				"An old commlog of a referral source is changed",
				"A referral source with commlogs is deleted"),
			new AskedRight(EnumPermType.RepeatChargeTool,0,
				"A repeating charge that was not made is noted for two patients"),
			new AskedRight(EnumPermType.ManageModule,0,
				"A message is sent to a room",
				"Two messages are acknowledged",
				"An old message is acknowledged"),
			//The lists that print postcards open from the Appointments module only.
			new AskedRight(EnumPermType.AppointmentsModule,0,
				"Recall postcards are printed for three patients",
				"Reactivation postcards are printed for three patients",
				"Confirmation postcards are printed for two patients"),
			new AskedRight(EnumPermType.AppointmentDelete,0,
				"The note of a deleted appointment is kept"),
			new AskedRight(EnumPermType.FamilyModule,0,
				"The note of a dropped discount plan is kept"),
			new AskedRight(EnumPermType.TextMessageSend,0,
				"A text message sent by CallFire is noted"),
		};
	}
}
