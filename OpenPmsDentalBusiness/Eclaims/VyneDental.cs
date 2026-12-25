using System;
using System.Diagnostics;
using System.IO;
using CodeBase;
using OpenPmsDentalBusiness;

namespace OpenPmsDentalBusiness.Eclaims {
	///<summary></summary>
	public class VyneDental {


		public VyneDental(){}

		///<summary>Sent when the exe was launched.</summary>
		public static ClaimLaunchResult Launch(Clearinghouse clearinghouse,int batchNum,ClaimLaunchReport claimLaunchReport=null){//Called from Eclaims.cs. Clinic-level clearinghouse passed in.
			try{
				ODFileUtils.ProcessStart(clearinghouse.ClientProgram);
			}
			catch(Exception ex) {
				if(ClaimExportFolder.IsTaken(clearinghouse,batchNum)) {//LEGACY-SEND, bug 37: another start of it, still running, has the claims
					return ClaimLaunchResult.NotKnown(ex.Message);
				}
				//LEGACY-SEND: the claims stay Waiting to Send, so their file must not go with the next start of the client program.
				ClaimExportFolder.RemoveFailed(clearinghouse.ExportPath,batchNum,claimLaunchReport??new ClaimLaunchReport());
				return ClaimLaunchResult.NotSent(ex.Message);
			}
			return ClaimLaunchResult.Sent(ClaimHandedOver.ProgramStarted);
		}
	}
}
