// The largest lecture PDF the lecturer routes accept, shared by the server guard and the browser form.
// Vercel rejects request bodies over 4.5 MB before route code runs.
export const MAX_UPLOAD_BYTES = 4 * 1024 * 1024;
export const MAX_UPLOAD_LABEL = "4 MB";
