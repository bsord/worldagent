import java.io.*;
import java.nio.file.*;
import java.nio.ByteBuffer;
import java.security.*;
import java.security.spec.X509EncodedKeySpec;
import javax.crypto.*;
import javax.crypto.spec.GCMParameterSpec;
import java.util.Arrays;
import world.prototype.QuestEnvelope;

// No secret arguments, output, environment variables, clipboard or plaintext staging files.
public final class SealQuest {
    static byte[] seal(byte[] input, PublicKey key) throws Exception {
        KeyGenerator g=KeyGenerator.getInstance("AES");
        g.init(256);
        SecretKey aes=g.generateKey();
        byte[] iv=new byte[12];
        new SecureRandom().nextBytes(iv);
        Cipher c=Cipher.getInstance("AES/GCM/NoPadding");
        c.init(Cipher.ENCRYPT_MODE,aes,new GCMParameterSpec(128,iv));
        byte[] raw=aes.getEncoded();
        try{
            byte[] wrapped=QuestEnvelope.wrap(Cipher.ENCRYPT_MODE,key).doFinal(raw);
            return ByteBuffer.allocate(412+input.length).put(wrapped).put(iv).put(c.doFinal(input)).array();
        } finally{Arrays.fill(raw,(byte)0);}
    }
    static void test()throws Exception {
        KeyPair pair=QuestEnvelope.generate();
        for(int n:new int[]{1,164,512}){
            byte[] dummy=new byte[n];Arrays.fill(dummy,(byte)'z');
            byte[] blob=seal(dummy,pair.getPublic());
            if(!Arrays.equals(dummy,QuestEnvelope.open(blob,pair.getPrivate())))throw new IOException();
            blob[blob.length-1]^=1;
            try{QuestEnvelope.open(blob,pair.getPrivate());throw new IOException();}
            catch(AEADBadTagException expected){}
        }
        System.out.println("Synthetic envelopes and tamper rejection passed");
    }
    public static void main(String[] args){
        try{
            if(args.length==0){test();return;}
            if(args.length!=4 || !"approved-usb-once".equals(args[0]))throw new IOException();
            Path path=Paths.get(args[1]);
            if(!Files.isRegularFile(path,LinkOption.NOFOLLOW_LINKS) || Files.isSymbolicLink(path.getParent()) || Files.size(path)>517)throw new IOException();
            PublicKey key=KeyFactory.getInstance("RSA").generatePublic(new X509EncodedKeySpec(Files.readAllBytes(Paths.get(args[2]))));
            if(((java.security.interfaces.RSAPublicKey)key).getModulus().bitLength()!=3072)throw new IOException();
            byte[] bytes=Files.readAllBytes(path),value=null;
            try{
                int start=bytes.length>=3 && bytes[0]==-17 && bytes[1]==-69 && bytes[2]==-65?3:0,end=bytes.length;
                if(end>start && bytes[end-1]==10)end--;
                if(end>start && bytes[end-1]==13)end--;
                if(end-start<1 || end-start>512)throw new IOException();
                for(int i=start;i<end;i++)if(bytes[i]<33 || bytes[i]>126)throw new IOException();
                value=Arrays.copyOfRange(bytes,start,end);
                Files.write(Paths.get(args[3]),seal(value,key),StandardOpenOption.CREATE_NEW);
            }finally{Arrays.fill(bytes,(byte)0);if(value!=null)Arrays.fill(value,(byte)0);}
        }catch(Throwable ignored){System.err.println("Sealing failed");System.exit(1);}
    }
}
