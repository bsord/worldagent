package world.prototype;

import android.app.Activity;
import android.content.Intent;
import android.os.Build;
import android.os.Bundle;
import android.speech.*;
import java.util.ArrayList;

// Only the platform's on-device service. Never fall back to the default service.
public final class QuestSpeech implements RecognitionListener {
    private static volatile QuestSpeech active;
    private static volatile String state="idle";
    private SpeechRecognizer engine;
    private boolean released,ready;
    private String text;
    private volatile String caption="";
    public static String caption(){
        QuestSpeech current=active;
        return current==null?"":current.caption;
    }

    public static boolean supported(Activity a) {
        try { return Build.VERSION.SDK_INT>=31 && SpeechRecognizer.isOnDeviceRecognitionAvailable(a); }
        catch(Exception e){ return false; }
    }
    public static void begin(Activity a) {
        cancel(a);
        QuestSpeech session=new QuestSpeech();
        active=session;
        state="starting";
        a.runOnUiThread(()->{
            if(active!=session) return;
            try {
                if(!supported(a)){session.fail("Offline speech unavailable");return;}
                session.engine=SpeechRecognizer.createOnDeviceSpeechRecognizer(a);
                session.engine.setRecognitionListener(session);
                Intent request=new Intent(RecognizerIntent.ACTION_RECOGNIZE_SPEECH)
                    .putExtra(RecognizerIntent.EXTRA_LANGUAGE_MODEL,RecognizerIntent.LANGUAGE_MODEL_FREE_FORM)
                    .putExtra(RecognizerIntent.EXTRA_PREFER_OFFLINE,true)
                    .putExtra(RecognizerIntent.EXTRA_PARTIAL_RESULTS,true)
                    .putExtra(RecognizerIntent.EXTRA_MAX_RESULTS,1);
                session.engine.startListening(request);
            } catch(Exception e){ session.fail("Could not start local speech"); }
        });
    }
    public static void finish(Activity a) {
        QuestSpeech s=active;
        if(s==null)return;
        a.runOnUiThread(()->{
            if(active!=s)return;
            s.released=true;
            if(s.text!=null){s.publish();return;}
            if(!s.ready){s.fail("Wait for Listening before speaking");return;}
            state="processing";
            try { s.engine.stopListening(); } catch(Exception e){s.fail("Could not finish speech");}
        });
    }
    public static void cancel(Activity a) {
        QuestSpeech old=active;
        active=null;
        state="idle";
        if(old!=null)a.runOnUiThread(old::close);
    }
    private void close(){
        if(engine!=null){
            try{ engine.cancel(); }catch(Exception ignored){}
            try{ engine.destroy(); }catch(Exception ignored){}
            engine=null;
        }
    }
    public static String poll(){ return state; }
    private void fail(String message){
        if(this!=active)return;
        active=null;
        state="!"+message;
        close();
    }
    private void publish(){
        if(this!=active)return;
        active=null;
        state="="+text;
        close();
    }
    public void onReadyForSpeech(Bundle b){if(this==active){ready=true;state="listening";}}
    public void onBeginningOfSpeech(){onReadyForSpeech(null);}
    public void onResults(Bundle b){
        if(this!=active)return;
        ArrayList<String> list=b==null?null:b.getStringArrayList(SpeechRecognizer.RESULTS_RECOGNITION);
        if(list==null || list.isEmpty() || list.get(0)==null){fail("No speech detected");return;}
        text=list.get(0).trim();
        if(text.isEmpty() || text.length()>600){fail("Try a shorter phrase");return;}
        caption=text;
        if(released)publish(); else state="captured";
    }
    public void onError(int n){
        if(text!=null)return;
        fail(n==6||n==7?"No speech detected":n==12||n==13?"Offline language unavailable":n==9?"Microphone permission needed":"Local speech error "+n);
    }
    public void onPartialResults(Bundle b){
        // Hypotheses replace one another. They can never authorize an edit.
        if(this!=active || text!=null || b==null)return;
        ArrayList<String> list=b.getStringArrayList(SpeechRecognizer.RESULTS_RECOGNITION);
        if(list==null || list.isEmpty() || list.get(0)==null)return;
        String best=list.get(0).trim();
        if(!best.isEmpty() && best.length()<=600)caption=best;
    }
    public void onEvent(int event,Bundle b){}
    public void onEndOfSpeech(){}
    public void onBufferReceived(byte[] b){}
    public void onRmsChanged(float f){}
}
