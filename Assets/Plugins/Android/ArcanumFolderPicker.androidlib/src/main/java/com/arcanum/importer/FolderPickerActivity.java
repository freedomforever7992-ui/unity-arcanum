package com.arcanum.importer;

import android.app.Activity;
import android.content.Intent;
import android.database.Cursor;
import android.net.Uri;
import android.os.Bundle;
import android.provider.DocumentsContract;
import android.provider.OpenableColumns;
import android.util.Log;

import java.lang.reflect.Method;

import java.io.File;
import java.io.FileOutputStream;
import java.io.InputStream;
import java.io.IOException;
import java.util.Locale;

public final class FolderPickerActivity extends Activity {
    private static final String TAG = "ArcanumFolderPicker";
    private static final int REQUEST_TREE = 48172;
    private static final String CALLBACK_OBJECT = "ArcanumDataImporter";
    private File stagingDirectory;
    private File finalDirectory;
    private int copiedFiles = 0;

    @Override
    protected void onCreate(Bundle state) {
        super.onCreate(state);
        String target = getIntent().getStringExtra("target_dir");
        if (target == null || target.trim().isEmpty()) {
            fail("Destination de copie invalide.");
            return;
        }
        finalDirectory = new File(target);
        File parent = finalDirectory.getParentFile();
        if (parent == null || (!parent.exists() && !parent.mkdirs())) {
            fail("Impossible de créer le dossier de destination.");
            return;
        }
        stagingDirectory = new File(parent, finalDirectory.getName() + ".importing");
        Intent picker = new Intent(Intent.ACTION_OPEN_DOCUMENT_TREE);
        picker.addFlags(Intent.FLAG_GRANT_READ_URI_PERMISSION | Intent.FLAG_GRANT_PERSISTABLE_URI_PERMISSION);
        try {
            startActivityForResult(picker, REQUEST_TREE);
        } catch (Exception e) {
            fail("Impossible d'ouvrir le sélecteur Android : " + e.getMessage());
        }
    }

    @Override
    protected void onActivityResult(int requestCode, int resultCode, Intent data) {
        super.onActivityResult(requestCode, resultCode, data);
        if (requestCode != REQUEST_TREE) return;
        if (resultCode != RESULT_OK || data == null || data.getData() == null) {
            fail("Sélection du dossier annulée.");
            return;
        }

        Uri treeUri = data.getData();
        int flags = data.getFlags() & (Intent.FLAG_GRANT_READ_URI_PERMISSION | Intent.FLAG_GRANT_WRITE_URI_PERMISSION);
        try {
            getContentResolver().takePersistableUriPermission(treeUri, flags);
        } catch (Exception ignored) {
            // The import is performed immediately; persistent URI access is not needed afterward.
        }

        new Thread(() -> {
            try {
                validateSourceRoot(treeUri);
                deleteRecursively(stagingDirectory);
                if (!stagingDirectory.mkdirs() && !stagingDirectory.isDirectory()) {
                    throw new IOException("Impossible de créer le dossier temporaire.");
                }
                String rootId = DocumentsContract.getTreeDocumentId(treeUri);
                copyDirectory(treeUri, rootId, stagingDirectory);
                validateCopiedRoot(stagingDirectory);

                deleteRecursively(finalDirectory);
                if (!stagingDirectory.renameTo(finalDirectory)) {
                    throw new IOException("Impossible de finaliser l'importation dans le stockage privé.");
                }
                send("OnImportCompleted", finalDirectory.getAbsolutePath());
                runOnUiThread(this::finish);
            } catch (Exception e) {
                Log.e(TAG, "Import failed", e);
                deleteRecursively(stagingDirectory);
                fail("Importation impossible : " + e.getMessage());
            }
        }).start();
    }

    private void validateSourceRoot(Uri treeUri) throws Exception {
        String rootId = DocumentsContract.getTreeDocumentId(treeUri);
        boolean[] found = new boolean[5];
        Uri children = DocumentsContract.buildChildDocumentsUriUsingTree(treeUri, rootId);
        String[] columns = { DocumentsContract.Document.COLUMN_DOCUMENT_ID,
                DocumentsContract.Document.COLUMN_DISPLAY_NAME,
                DocumentsContract.Document.COLUMN_MIME_TYPE };
        try (Cursor cursor = getContentResolver().query(children, columns, null, null, null)) {
            if (cursor == null) throw new IOException("Le dossier sélectionné est inaccessible.");
            while (cursor.moveToNext()) {
                String name = cursor.getString(1);
                String mime = cursor.getString(2);
                if ("arcanum1.dat".equalsIgnoreCase(name)) found[0] = true;
                if ("arcanum2.dat".equalsIgnoreCase(name)) found[1] = true;
                if ("arcanum3.dat".equalsIgnoreCase(name)) found[2] = true;
                if ("arcanum4.dat".equalsIgnoreCase(name)) found[3] = true;
                if ("modules".equalsIgnoreCase(name) && DocumentsContract.Document.MIME_TYPE_DIR.equals(mime)) found[4] = true;
            }
        }
        for (int i = 0; i < found.length; i++) {
            if (!found[i]) throw new IOException("Le dossier choisi ne semble pas être le dossier Arcanum : archives principales ou dossier modules manquants.");
        }
    }

    private void validateCopiedRoot(File root) throws IOException {
        String[] required = { "arcanum1.dat", "arcanum2.dat", "arcanum3.dat", "arcanum4.dat" };
        for (String name : required) {
            File file = new File(root, name);
            if (!file.isFile() || file.length() == 0) throw new IOException("Fichier absent ou vide : " + name);
        }
        if (!new File(root, "modules").isDirectory()) throw new IOException("Dossier modules absent après la copie.");
    }

    private void copyDirectory(Uri treeUri, String documentId, File destination) throws Exception {
        Uri children = DocumentsContract.buildChildDocumentsUriUsingTree(treeUri, documentId);
        String[] columns = { DocumentsContract.Document.COLUMN_DOCUMENT_ID,
                DocumentsContract.Document.COLUMN_DISPLAY_NAME,
                DocumentsContract.Document.COLUMN_MIME_TYPE };
        try (Cursor cursor = getContentResolver().query(children, columns, null, null, null)) {
            if (cursor == null) throw new IOException("Impossible de lire un sous-dossier.");
            while (cursor.moveToNext()) {
                String childId = cursor.getString(0);
                String displayName = safeName(cursor.getString(1));
                String mime = cursor.getString(2);
                File output = new File(destination, displayName);
                if (DocumentsContract.Document.MIME_TYPE_DIR.equals(mime)) {
                    if (!output.exists() && !output.mkdirs()) throw new IOException("Création impossible : " + displayName);
                    copyDirectory(treeUri, childId, output);
                } else {
                    Uri fileUri = DocumentsContract.buildDocumentUriUsingTree(treeUri, childId);
                    copyFile(fileUri, output);
                    copiedFiles++;
                    send("OnImportProgress", "Fichiers copiés : " + copiedFiles);
                }
            }
        }
    }

    private void copyFile(Uri source, File destination) throws IOException {
        try (InputStream input = getContentResolver().openInputStream(source);
             FileOutputStream output = new FileOutputStream(destination)) {
            if (input == null) throw new IOException("Lecture impossible : " + destination.getName());
            byte[] buffer = new byte[1024 * 1024];
            int read;
            while ((read = input.read(buffer)) != -1) output.write(buffer, 0, read);
            output.getFD().sync();
        }
    }

    private String safeName(String name) throws IOException {
        if (name == null || name.trim().isEmpty() || ".".equals(name) || "..".equals(name)
                || name.contains("/") || name.contains("\\")) {
            throw new IOException("Nom de fichier ou dossier non valide.");
        }
        return name;
    }

    private static void deleteRecursively(File file) {
        if (file == null || !file.exists()) return;
        if (file.isDirectory()) {
            File[] children = file.listFiles();
            if (children != null) for (File child : children) deleteRecursively(child);
        }
        file.delete();
    }

    private void send(String method, String message) {
    try {
        Class<?> unityPlayer = Class.forName(
            "com.unity3d.player.UnityPlayer"
        );

        Method sendMessage = unityPlayer.getMethod(
            "UnitySendMessage",
            String.class,
            String.class,
            String.class
        );

        sendMessage.invoke(
            null,
            CALLBACK_OBJECT,
            method,
            message == null ? "" : message
        );

    } catch (Exception e) {
        Log.e(TAG, "Erreur de communication avec Unity", e);
    }
    }

    private void fail(String message) {
        send("OnImportError", message);
        runOnUiThread(this::finish);
    }
