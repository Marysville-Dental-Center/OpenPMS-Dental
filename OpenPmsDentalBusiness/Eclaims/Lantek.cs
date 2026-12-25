using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using CodeBase;

namespace OpenPmsDentalBusiness.Eclaims {
	class Lantek {
		public Lantek() {
			
		}
		public static ClaimLaunchResult Launch(Clearinghouse clearinghouseClin,int batchNum,ClaimLaunchReport claimLaunchReport=null){ //called from Eclaims.cs. Clinic-level clearinghouse passed in.
			try{
				//call the client program
				ODFileUtils.ProcessStart(clearinghouseClin.ClientProgram);
			}
			catch(Exception ex){
				//X12.Rollback(clearinghouseClin,batchNum);//doesn't actually do anything
				if(ClaimExportFolder.IsTaken(clearinghouseClin,batchNum)) {//LEGACY-SEND, bug 37: another start of it, still running, has the claims
					return ClaimLaunchResult.NotKnown(ex.Message);
				}
				//LEGACY-SEND: the claims stay Waiting to Send, so their file must not go with the next start of the client program.
				ClaimExportFolder.RemoveFailed(clearinghouseClin.ExportPath,batchNum,claimLaunchReport??new ClaimLaunchReport());
				return ClaimLaunchResult.NotSent(ex.Message);
			}
			return ClaimLaunchResult.Sent(ClaimHandedOver.ProgramStarted);
		}
	}
}
