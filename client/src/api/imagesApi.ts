import { request } from "./clientNotesApi";

/** The image types the server accepts. Listing them makes iPhones convert HEIC photos to JPEG. */
export const IMAGE_TYPES = "image/jpeg,image/png,image/gif,image/webp";
export const MAX_IMAGE_MB = 20;

export const ImagesApi = {
    /** Uploads an image and returns the path to use in Markdown, such as images/3f9a….jpg */
    upload: (file: File) => {
        const body = new FormData();
        body.append("file", file);
        return request<{ path: string }>("/api/images", { method: "POST", body });
    },
};
