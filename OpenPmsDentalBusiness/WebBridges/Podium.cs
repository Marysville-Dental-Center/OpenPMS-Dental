using OpenPmsDentalBusiness;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Net;
using System.Text;
using System.Linq;
using CodeBase;
using System.Reflection;

namespace OpenPmsDentalBusiness {
	///<summary>Podium's program link: its properties. OS-VENDOR (docs/specs/od-service-jobs-api.md, section 5): the review invitations are sent by
	///the OpenPMS API's PodiumInvitations job (feature Podium on /programlinks); the program's thread, its query, its web call and its commlogs moved
	///there, and the API token is the API's credential (setSystemProgramLinkCredentials), never kept here.</summary>
	public class Podium {
		///<summary>OS-VENDOR: makes the Integration name row (Headquarters', blank) when it is missing: the integration name Podium issued the practice,
		///which the API sends; without it the program link is not usable (no default, never Open Dental's). Returns true when it was made.</summary>
		public static bool EnsureIntegrationNameRow(long programNum) {
			if(programNum==0 || ProgramProperties.GetForProgram(programNum).Exists(x => x.PropertyDesc==PropertyDescs.IntegrationName && x.ClinicNum==0)) {
				return false;
			}
			ProgramProperties.InsertIfMissing(programNum,PropertyDescs.IntegrationName,0,"",false,false);
			return true;
		}

		public class PropertyDescs {
			///<summary>No longer used (OS-VENDOR): the API sends the invitations from no particular computer.</summary>
			public static string ComputerNameOrIP="Enter your computer name or IP (required)";
			///<summary>OS-VENDOR: the integration name Podium issued the practice (Headquarters' row), read by the OpenPMS API.</summary>
			public static string IntegrationName=OpenPmsDentalBusiness.Api.ProgramLinks.ProgramLinkRules.PodiumIntegrationNameDesc;
			public static string APIToken="Enter your API Token (required)";
			public static string LocationID="Enter your Location ID (required)";
			///<summary>Renamed from the text Open Dental used by fork migration step 2026112451 (ProgramPropertyDescRenameStep).</summary>
			public static string UseService=ForkMigrations.FeatureSteps.ProgramPropertyDescRenames.PodiumUseService;
			public static string ApptSetCompletedMinutes="Send after appointment completed (minutes)";
			public static string ApptTimeArrivedMinutes="Send after appointment time arrived (minutes)";
			public static string ApptTimeDismissedMinutes="Send after appointment time dismissed (minutes)";
			public static string ExistingPatientTriggerType="Existing patient trigger type";
			public static string NewPatientTriggerType="New patient trigger type";
			///<summary>This is used in the Chart and the Account. 
			///The string is an identifier for the database and should not be changed</summary>
			public static string ShowCommlogsInChartAndAccount="Show Commlogs In Chart";
		}
	}

	public enum ReviewInvitationTrigger {
		AppointmentCompleted,
		AppointmentTimeArrived,
		AppointmentTimeDismissed
	}
}







