package world.prototype;

import android.app.Activity;
import java.io.*;
import java.security.KeyPair;
import java.util.Arrays;

// One short-lived exchange only on an explicit USB setup launch. The external
// directory carries public data and authenticated ciphertext, never plaintext.
public final class QuestSetup {
    private static boolean started;
    public static synchronized boolean check(Activity a) {
        if(started)return false;
        started=true;
        String id=a.getIntent().getStringExtra("lantern_setup");
        if(id==null || !id.matches("[0-9a-f]{32}"))return false;
        a.getIntent().removeExtra("lantern_setup");
        File dir=a.getExternalFilesDir(null);
        if(dir==null)return true;
        new Thread(()->run(a,dir,id),"Lantern setup").start();
        return true;
    }
    static void write(File target,byte[] data)throws IOException {
        File tmp=new File(target.getPath()+".tmp");
        try(FileOutputStream f=new FileOutputStream(tmp)){ f.write(data); }
        if(!tmp.renameTo(target))throw new IOException();
    }
    static void run(Activity a,File dir,String id){
        File pub=new File(dir,id+".pub"), box=new File(dir,id+".box"), result=new File(dir,id+".status");
        byte[] raw=null;
        String status="failed";
        try{
            boolean local=QuestSpeech.supported(a);
            if(QuestVault.present(a)){ status="occupied";return; }
            KeyPair pair=QuestEnvelope.generate();
            write(pub,pair.getPublic().getEncoded());
            long limit=android.os.SystemClock.elapsedRealtime()+120000;
            while(!box.exists() && android.os.SystemClock.elapsedRealtime()<limit)Thread.sleep(250);
            if(!box.exists()){status="timeout";return;}
            if(box.length()>924)return;
            byte[] data=new byte[(int)box.length()];
            try(DataInputStream f=new DataInputStream(new FileInputStream(box))){ f.readFully(data); }
            raw=QuestEnvelope.open(data,pair.getPrivate());
            String value=new String(raw,"US-ASCII");
            if(QuestVault.save(a,value) && value.equals(QuestVault.load(a)))
                status=local?"saved-local":"saved-no-speech";
        }catch(Exception ignored){}
        finally{
            if(raw!=null)Arrays.fill(raw,(byte)0);
            pub.delete();box.delete();
            try{write(result,status.getBytes("US-ASCII"));}catch(IOException ignored){}
        }
    }
}
