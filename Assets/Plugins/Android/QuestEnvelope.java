package world.prototype;

import java.security.*;
import java.security.spec.MGF1ParameterSpec;
import java.util.Arrays;
import javax.crypto.*;
import javax.crypto.spec.*;

public final class QuestEnvelope {
    public static KeyPair generate() throws Exception {
        KeyPairGenerator gen=KeyPairGenerator.getInstance("RSA");
        gen.initialize(3072);
        return gen.generateKeyPair();
    }
    public static Cipher wrap(int mode,Key key) throws Exception {
        Cipher c=Cipher.getInstance("RSA/ECB/OAEPPadding");
        c.init(mode,key,new OAEPParameterSpec("SHA-256","MGF1",MGF1ParameterSpec.SHA256,PSource.PSpecified.DEFAULT));
        return c;
    }
    public static byte[] open(byte[] blob,PrivateKey key) throws Exception {
        if(blob.length<413 || blob.length>924)throw new GeneralSecurityException();
        byte[] raw=wrap(Cipher.DECRYPT_MODE,key).doFinal(blob,0,384);
        try {
            Cipher c=Cipher.getInstance("AES/GCM/NoPadding");
            c.init(Cipher.DECRYPT_MODE,new SecretKeySpec(raw,"AES"),new GCMParameterSpec(128,blob,384,12));
            return c.doFinal(blob,396,blob.length-396);
        } finally {Arrays.fill(raw,(byte)0);}
    }
}
