using System;
using System.IO;
using Terraria.ModLoader;

namespace KiSpaceDamageCalc
{
	public class KiSpaceDamageCalc : Mod
	{
		public static string ModRoot => AppContext.BaseDirectory;
        internal enum NetMessageType : byte
        {
            ServerData = 0,       // 已废弃：客户端不再轮询服务器 Tick
			StartRecording = 1,
			EndRecording = 2,
			PlayerDamaged = 3,    // 兼容保留：新客户端不再发送，服务端仍能处理旧客户端的包
			AllDamageData = 4,
			ClientLanguage = 5
        }

        public override void HandlePacket(BinaryReader reader, int whoAmI)
        {
			NetMessageType msgType = (NetMessageType)reader.ReadByte();
			switch (msgType)
			{
				case NetMessageType.StartRecording:
					DamageCalcClient.ReceiveStartFromServer();
					break;
				case NetMessageType.EndRecording:
					DamageCalcClient.ReceiveEndFromServer();
					break;
				case NetMessageType.PlayerDamaged:
					DamageCalcServer.ReceivePlayerDamaged(reader);
					break;
				case NetMessageType.AllDamageData:
					DamageCalcServer.ReceiveAllDamageDataFromClient(reader);
					break;
				case NetMessageType.ClientLanguage:
					DamageCalcServer.ReceiveClinetLanguageFromServer(reader);
					break;
			}
        }
	}
}
