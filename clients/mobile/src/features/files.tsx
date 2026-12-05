import { useState } from "react";
import { Image } from "expo-image";
import * as Sharing from "expo-sharing";
import { preview, upload, type Asset } from "../native";
import {
  Button,
  Card,
  Feedback,
  Row,
  Txt,
  useAction,
  useData,
  useUI,
} from "../ui";
import { Empty, Pager, Status } from "./shared";

export function Picker({
  owner,
  id,
  done,
}: {
  owner: string;
  id: string | null;
  done: (asset: Asset) => Promise<void>;
}) {
  const u = useUI(),
    a = useAction();
  const pick = (photo: boolean) =>
    a.run(async () => {
      const v = await upload(owner, id, photo);
      if (v) await done(v);
    });
  return (
    <>
      <Row>
        <Button
          title={u.t("upload")}
          disabled={a.busy}
          onPress={() => void pick(false)}
        />
        <Button
          title={u.t("photo")}
          disabled={a.busy}
          onPress={() => void pick(true)}
        />
      </Row>
      <Status text={a.message} />
    </>
  );
}
export function OpenFile({ id, name }: { id: string; name?: string }) {
  const u = useUI(),
    a = useAction();
  const [image, setImage] = useState("");
  return (
    <>
      <Button
        title={name || u.t("preview")}
        disabled={a.busy}
        onPress={() =>
          void a.run(async () => {
            const file = await preview(id);
            if (/^image\/(png|jpeg|webp|gif)$/i.test(file.type))
              setImage(file.uri);
            else if (await Sharing.isAvailableAsync())
              await Sharing.shareAsync(file.uri, {
                mimeType: file.type,
                dialogTitle: file.name,
              });
          })
        }
      />
      {!!image && (
        <Image
          accessibilityLabel={name || u.t("preview")}
          source={{ uri: image }}
          style={{ height: 240, width: "100%" }}
          contentFit="contain"
          cachePolicy="none"
        />
      )}
      <Status text={a.message} />
    </>
  );
}
export function Files() {
  const u = useUI(),
    [page, setPage] = useState(1),
    data = useData<Asset[]>("files/mine?pageSize=20&page=" + page);
  return (
    <>
      {u.can("Files.Upload") && (
        <Picker owner="MyFiles" id={null} done={async () => u.reload()} />
      )}
      <Feedback error={data.error} loading={!data.error && !data.value} />
      <Empty rows={data.value} />
      {data.value?.map((v) => (
        <Card key={v.id}>
          <Txt muted>
            {v.contentType} · {Math.ceil(v.sizeBytes / 1024)} KB
          </Txt>
          <OpenFile id={v.id} name={v.originalFileName} />
        </Card>
      ))}
      <Pager page={page} set={setPage} more={data.value?.length === 20} />
    </>
  );
}
