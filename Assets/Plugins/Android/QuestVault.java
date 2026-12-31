package world.prototype;

import android.content.Context;
import android.security.keystore.KeyGenParameterSpec;
import android.security.keystore.KeyProperties;
import android.util.AtomicFile;
import java.io.*;
import java.security.KeyStore;
import java.util.Arrays;
import javax.crypto.*;
import javax.crypto.spec.GCMParameterSpec;

// App UID + Android profile scoped. No external storage, preferences, cloud backup or logging.
public final class QuestVault {
    private static final String ALIAS = "world.prototype.openai.v1";
    private static KeyStore store() throws Exception {
        KeyStore ks = KeyStore.getInstance("AndroidKeyStore");
        ks.load(null);
        return ks;
    }
    private static AtomicFile file(Context context) {
        return new AtomicFile(new File(context.getNoBackupFilesDir(), ALIAS));
    }
    public static synchronized boolean present(Context context) { return file(context).getBaseFile().exists(); }
    public static synchronized boolean remove(Context context) {
        boolean deleted = false;
        try {
            KeyStore ks = store();
            if (ks.containsAlias(ALIAS)) ks.deleteEntry(ALIAS);
            deleted = !ks.containsAlias(ALIAS);
        } catch (Exception ignored) {}
        try {
            AtomicFile out = file(context);
            out.delete();
            return deleted && !out.getBaseFile().exists();
        } catch (Exception ignored) { return false; }
    }
    public static synchronized boolean save(Context context, String value) {
        byte[] raw = null;
        try {
            if (!value.matches("[!-~]{1,512}")) return false;
            KeyStore ks = store();
            if (ks.containsAlias(ALIAS)) return false; // deliberate removal before replacement
            KeyGenerator gen = KeyGenerator.getInstance(KeyProperties.KEY_ALGORITHM_AES, "AndroidKeyStore");
            gen.init(new KeyGenParameterSpec.Builder(ALIAS,
                KeyProperties.PURPOSE_ENCRYPT | KeyProperties.PURPOSE_DECRYPT)
                .setKeySize(256).setBlockModes(KeyProperties.BLOCK_MODE_GCM)
                .setEncryptionPaddings(KeyProperties.ENCRYPTION_PADDING_NONE).build());
            Cipher cipher = Cipher.getInstance("AES/GCM/NoPadding");
            cipher.init(Cipher.ENCRYPT_MODE, gen.generateKey());
            byte[] iv = cipher.getIV();
            if (iv.length != 12) return false;
            raw = value.getBytes("US-ASCII");
            byte[] sealed = cipher.doFinal(raw);
            AtomicFile out = file(context);
            FileOutputStream stream = out.startWrite();
            try {
                stream.write(iv);
                stream.write(sealed);
                out.finishWrite(stream);
            } catch (Exception e) { out.failWrite(stream); return false; }
            return true;
        } catch (Exception ignored) { return false; }
        finally { if (raw != null) Arrays.fill(raw,(byte)0); }
    }
    public static synchronized String load(Context context) {
        byte[] raw = null;
        try (FileInputStream stream = file(context).openRead()) {
            long size = stream.getChannel().size();
            if (size < 29 || size > 540) return "";
            byte[] data = new byte[(int)size];
            new DataInputStream(stream).readFully(data);
            Cipher cipher = Cipher.getInstance("AES/GCM/NoPadding");
            cipher.init(Cipher.DECRYPT_MODE,store().getKey(ALIAS,null),
                        new GCMParameterSpec(128,data,0,12));
            raw = cipher.doFinal(data,12,data.length-12);
            return new String(raw,"US-ASCII");
        } catch (Exception ignored) { return ""; }
        finally { if (raw != null) Arrays.fill(raw,(byte)0); }
    }
}
