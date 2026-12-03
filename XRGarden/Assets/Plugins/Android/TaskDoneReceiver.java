package mixed.world.xrgarden;

import android.content.BroadcastReceiver;
import android.content.Context;
import android.content.Intent;
import org.json.JSONObject;
import com.unity3d.player.UnityPlayer;

/**
 * Receives mixed.world.xrgarden.TASK_DONE broadcasts from other apps (e.g. the To-Do app)
 * and forwards them to the GardenBridge GameObject in Unity.
 */
public class TaskDoneReceiver extends BroadcastReceiver {
    public static final String ACTION = "mixed.world.xrgarden.TASK_DONE";

    @Override
    public void onReceive(Context context, Intent intent) {
        if (!ACTION.equals(intent.getAction())) return;
        try {
            JSONObject json = new JSONObject();
            json.put("taskId", intent.getStringExtra("taskId"));
            json.put("title", intent.getStringExtra("title"));
            json.put("difficulty", intent.getIntExtra("difficulty", 1));
            UnityPlayer.UnitySendMessage("GardenBridge", "OnTaskDone", json.toString());
        } catch (Exception e) {
            android.util.Log.w("XRGarden", "TaskDoneReceiver failed", e);
        }
    }
}
