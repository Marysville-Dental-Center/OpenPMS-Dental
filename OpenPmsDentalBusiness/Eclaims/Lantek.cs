using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using CodeBase;

namespace OpenPmsDentalBusiness.Eclaims {
	class Lantek {
		public static string ErrorMessage="";
		public Lantek() {
			
		}
		public static bool Launch(Clearinghouse clearinghouseClin,int batchNum,ClaimLaunchReport claimLaunchReport=null){ //called from Eclaims.cs. Clinic-level clearinghouse passed in.
			try{
				//call the client program
				ODFileUtils.ProcessStart(clearinghouseClin.ClientProgram);
			}
			catch(Exception ex){
				//X12.Rollback(clearinghouseClin,batchNum);//doesn't actually do anything
				ErrorMessage=ex.Message;
				//LEGACY-SEND: the claims stay Waiting to Send, so their file must not go with the next start of the client program.
				ClaimExportFolder.RemoveFailed(clearinghouseClin.ExportPath,batchNum,claimLaunchReport??new ClaimLaunchReport());
				return false;
			}
			return true;
		}
	}
}
